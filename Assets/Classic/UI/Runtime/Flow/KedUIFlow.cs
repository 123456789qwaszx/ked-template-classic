using System;
using System.Collections.Generic;
using Ked.Progression;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 화면 이벤트를 재생 · 호스트에 잇는다. 화면 전환 · 스택 · 포커스 되돌리기 · Root 막기는 UIManager(UIPF)가 한다.
    public sealed partial class KedUIFlow : IPresentationView, IChapterEndView, IDisposable
    {
        private readonly UIManager _ui;
        private readonly Func<Type, UIPresentationSpec> _presentationOf;
        private readonly Localizer _texts;
        private readonly ModalControls _modals;

        // 재생 쪽 — 조립 결과 · 재생 모드 · 씬 부품(타자기 · 오디오 · 무대).
        private PresentationRuntime _runtime;
        private PlaybackRuntimeState _playbackState;
        private AutoAdvanceScheduler _autoAdvance;
        private EllipsisBreathTypewriter _typewriter;
        private AudioSystem _audio;
        private PresentationUIRoot _stage;

        private ProgressionLauncher _launcher;
        private ManualSaveFlow _saves;
        private KedExampleCard _example;
        private Func<bool> _hasResumePoint;

        private bool _configured;
        public ClassicLibrary Library { get; set; }
        public bool OnlyRead => SettingsValues.ReadOnlySkip;
        public bool Skipping => _playbackState?.IsRapidSkipMode == true;

        // 타이틀로 나가는 중(ExitAsync를 기다리는 동안). 정지와 되감기·메뉴가 겹치지 않게.
        private bool _exiting;

        public KedUIFlow(
            UIManager ui,
            Localizer texts,
            Func<Type, UIPresentationSpec> presentationOf)
        {
            _ui = ui;
            _texts = texts;
            _presentationOf = presentationOf;
            _playScreen = ui.GetUI<PlayScreen>();
            _modals = new ModalControls(ui, presentationOf, Unbind);
        }

        public void Configure(
            PresentationRuntime runtime,
            PlaybackRuntimeState playbackState,
            AdvanceInputPoller inputPoller,
            EllipsisBreathTypewriter typewriter,
            AutoAdvanceScheduler autoAdvance,
            AudioSystem audio,
            IScriptLineLookup scriptLines,
            PresentationUIRoot stage,
            ProgressionLauncher launcher,
            ManualSaveFlow saves,
            KedExampleCard example,
            Func<bool> hasResumePoint,
            ScenarioDefinition story)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(KedUIFlow));
            if (_configured)
                throw new InvalidOperationException("[Ked UI] 흐름은 한 번만 잇는다.");

            _runtime = runtime;
            _playbackState = playbackState;
            _autoAdvance = autoAdvance;
            _typewriter = typewriter;
            _audio = audio;
            _stage = stage;
            _launcher = launcher;
            _saves = saves;
            _example = example;
            _hasResumePoint = hasResumePoint;
            _story = story;

            ConfigureSettings();
            if (_audio?.Voice != null) _audio.Voice.SpeakerGain = VoiceGain;
            ConfigurePlay(inputPoller);
            ConfigureBacklog(scriptLines);
            ConfigureSlots();
            _configured = true;
        }

        // 이벤트가 없는 재생 상태(퀵메뉴 켜짐 · 다시 듣기 보이스)를 화면에 맞춘다.
        private void RefreshPlaybackState()
        {
            if (!_configured)
                return;

            _controls.RefreshModes();
            _backlog.RefreshVoice();
        }

        #region 목적지

        // 타이틀로. 열린 Panel을 모두 닫고 Root를 타이틀로 바꾼다. 재생은 호스트가 이미 끝냈다(ExitAsync).
        private void HandleGoToTitle()
        {
            CloseAllPanels();

            Library?.Flush(true);
            AutoSaveStatus(false);
            // 의도를 비우고(Hold) 맞추면(Release) 흐르던 곡이 끊김.
            BgmPlayer bgm = _audio.Bgm;
            bgm?.Hold();
            bgm?.Release();

            OpenTitle();
        }

        // 나가는 동안(ExitAsync)은 Root를 막는다.
        // 되감기, 퀵메뉴가 정지와 겹치지 않게.
        // 다음 SwitchRoot에서 다시 품.
        private async void ReturnToTitle()
        {
            if (_disposed || _exiting) return;
            _exiting = true;

            try
            {
                StopFastForward();
                CloseAllPanels();

                if (_ui.CurrentRoot != null && _ui.CurrentRoot.TryGetComponent(out CanvasGroup root))
                    root.interactable = false;

                if (_launcher != null)
                    await _launcher.ExitAsync();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                _exiting = false;
                if (!_disposed) HandleGoToTitle();
            }
        }

        #endregion

        #region 호스트

        private PlaybackFeatureController Features => _runtime?.Features;

        private bool IsRunning => _runtime?.Host?.IsRunning == true;

        private bool IsPlayRoot => _ui.CurrentRoot == _playScreen;

        // 빨리 넘기기는 버튼으로 켜면(Ctrl과 달리) 스스로 꺼지지 않는다. 회차를 떠나거나 바꿀 때 끈다 —
        // 그러지 않으면 다음 회차의 첫 줄부터 넘어간다. 자동 진행은 옛 UI와 같이 둔다.
        private void StopFastForward()
        {
            if (_playbackState.IsRapidSkipMode)
                Features.EndRapidSkip();
        }

        private string Text(string key) => KedUIUtil.Text(_texts, key);

        #endregion

        #region 화면 — UIManager를 부른다

        private UIPresentationSpec Presentation<T>() => _presentationOf(typeof(T));

        // 기존 패널로 되돌아가며 사라지는 창도 일반 닫기와 같은 경로로 정리한다.
        private void PushPanel<T>(Action<T> presented) where T : UIBase, IUIPanel =>
            _ui.PushPanel<T>(Presentation<T>(), presented, afterClosed: _modals.OnPanelClosed);

        private void ClosePanel() => _ui.PopPanel(_modals.OnPanelClosed);

        private void CloseAllPanels() => _ui.PopAllPanels(_modals.OnPanelClosed);

        // Esc 한 번에 맨 위 한 층만 — 안내 → 확인, 크레딧 → 건너뛰기 확인,
        // 설정 → 저장하고 닫기, 그 밖 → 한 층 닫기. Panel이 없고 UI를 숨겼으면 다시 보인다.
        private void HandleCancel()
        {
            if (_modals.TryCancel())
                return;

            switch (_ui.TopPanel)
            {
                case null:
                    if (IsPlayRoot && _playScreen.IsHudHidden)
                        _controls.RestoreHud();
                    else if (IsPlayRoot && IsRunning)
                        OpenMenu();
                    else if (HomeVisible)
                        HandleQuitClicked();
                    break;
                case EpisodeEndPanel end:
                    end.RequestSkip();
                    break;
                case ExtraPanel:
                    BackFromExtra();
                    break;
                case SettingsPanel:
                    CloseSettings();
                    break;
                default:
                    ClosePanel();
                    break;
            }
        }

        #endregion

        #region UIContext
        
        private readonly Dictionary<UIBase, List<Action>> _cleanupByOwner = new();
        
        private void BindView<T>(T owner, Action<T> apply)
            where T : UIBase
        {
            Unbind(owner);
            apply(owner);
        }
    
        private void AddBinding<T>(T owner, Action<T> attach, Action<T> detach)
            where T : UIBase
        {
            attach(owner);
            AddCleanup(owner, () => detach(owner));
        }
    
        private void AddCleanup(UIBase owner, Action cleanup)
        {
            if (!_cleanupByOwner.TryGetValue(owner, out List<Action> cleanups))
            {
                cleanups = new List<Action>();
                _cleanupByOwner[owner] = cleanups;
            }
    
            cleanups.Add(cleanup);
        }
    
        private void Unbind(UIBase owner)
        {
            if (!_cleanupByOwner.TryGetValue(owner, out List<Action> cleanups))
                return;
    
            RunCleanups(cleanups);
            _cleanupByOwner.Remove(owner);
        }
    
        private void UnbindAll()
        {
            foreach (var kv in _cleanupByOwner)
                RunCleanups(kv.Value);
    
            _cleanupByOwner.Clear();
        }
    
        private static void RunCleanups(List<Action> cleanups)
        {
            for (int i = cleanups.Count - 1; i >= 0; i--)
                cleanups[i]?.Invoke();
        }
    
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _configured = false;
            _retry?.TrySetCanceled();
            if (_dialog != null) CloseDialog();
            CancelDisplayChange();
            ReleaseDialogue();
            _slotControls?.Dispose();
            _modals.Dispose();
            UnbindAll();
            _backlog?.Dispose();
            _controls?.Dispose();
        }
        
        #endregion
    }
}
