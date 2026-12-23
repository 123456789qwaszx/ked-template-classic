namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private readonly PlayScreen _playScreen;
        private PlayScreenControls _controls;
        private bool _waitForVoice = true;

        internal bool TryReplaceDisplayedBody(TMPro.TMP_Text target, string body) =>
            _playScreen.Dialogue.TryReplaceDisplayedBody(target, body);

        private void ConfigurePlay(AdvanceInputPoller inputPoller)
        {
            _controls = new PlayScreenControls(_ui, _runtime, _playbackState, inputPoller, _typewriter)
            {
                ChapterLabel = ChapterLabel,
                OnlyRead = () => OnlyRead,
                ResumeAutoAfterChoice = () => SettingsValues.ResumeAutoAfterChoice,
                CanSave = () => ReadingReady,
                BlockLocalInput = () => !UnityEngine.Application.isFocused,
                IsTransitioning = () => _exiting || Blocked || _launcher.IsTransitioning,
            };
        }

        private void ApplyReadingOptions()
        {
            _playScreen.SetReadingOutline(SettingsValues.Outline);

            // 최초 조립은 음성 대기가 켜져 있다. 변경할 때만 같은 스케줄러의 재생 감시 대상을 바꾼다.
            // 실제 음성 재생과 백로그의 다시 듣기는 조립부가 만든 기존 컨트롤러가 계속 맡는다.
            bool wait = SettingsValues.WaitForVoice;
            if (_autoAdvance == null || wait == _waitForVoice) return;
            _autoAdvance.Initialize(_playbackState, _runtime.AdvanceDispatcher,
                wait ? new LineVoiceController(_audio.Voice) : null, () => UnityEngine.Time.unscaledTimeAsDouble);
            _autoAdvance.ResetAutoAdvanceTimer();
            _waitForVoice = wait;
        }

        // 무대와 화면 전환, 메뉴·백로그의 목적지는 Classic이 결정한다.
        private void OpenPlay()
        {
            if (_stage != null && !_stage.gameObject.activeSelf)
                _stage.gameObject.SetActive(true);

            bool entering = !IsPlayRoot;
            _ui.SwitchRoot<PlayScreen>(
                Presentation<PlayScreen>(),
                afterPresented: root =>
                {
                    BindView(root, ApplyBindings);
                    AddCleanup(root, _controls.Unbind);
                    _controls.Present(entering);
                },
                afterClosed: Unbind);
        }

        private void ApplyBindings(PlayScreen root)
        {
            AddBinding(root,
                r => r.SaveClicked += OpenPlaySave,
                r => r.SaveClicked -= OpenPlaySave);

            AddBinding(root,
                r => r.BacklogClicked += OpenBacklog,
                r => r.BacklogClicked -= OpenBacklog);

            AddBinding(root,
                r => r.MenuClicked += OpenMenu,
                r => r.MenuClicked -= OpenMenu);
        }

        private void ShowSaveWait() => QuickFeedback(_playScreen.CanSaveReadingPage
            ? T("대사 출력 후 저장할 수 있습니다.", "Wait for the line to finish.")
            : T("마지막 면에서 저장할 수 있습니다.", "Save on the last page."));

        private void OpenPlaySave()
        {
            if (_controls.UiOwnsInput || _playScreen.Options.IsShowing || _saves?.CanSave != true) return;
            if (!CanWriteSlot) { ShowSaveWait(); return; }
            StopFastForward();
            OpenSave();
        }

        private string ChapterLabel() =>
            _launcher?.CurrentChapter != null
                ? ChapterName(_launcher.CurrentChapter)
                : Text(_example?.NameKey);
    }
}
