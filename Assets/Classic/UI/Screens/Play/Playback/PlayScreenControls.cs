using System;
using System.Threading;
using Ked.Presentation.Core;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 한 UIManager에 등록한 PlayScreen과 재생 런타임을 잇는다.
    /// 입력 차단은 타이틀에서도 유지하고 버튼과 줄 알림은 화면이 열려 있을 때만 받는다.
    /// </summary>
    public sealed class PlayScreenControls : IDisposable, ILineRevealHandler
    {
        private readonly UIManager _ui;
        private readonly PlayScreen _screen;
        private readonly PresentationRuntime _runtime;
        private readonly PlaybackRuntimeState _state;
        private readonly AdvanceInputPoller _poller;
        private readonly Func<bool> _previousBlock;
        private bool _bound;
        private bool _disposed;
        private bool _quickFolded = true;
        private bool _pinned;
        private int _uiInputFrame = -1;
        private int _readFrame = -1;
        private readonly EllipsisBreathTypewriter _typewriter;
        private LinePresentationContext _typing;
        private PlayLineScroll _pages;

        public Func<string> ChapterLabel { get; set; }
        public Func<bool> IsTransitioning { get; set; }
        public Func<bool> OnlyRead { get; set; }
        public Func<bool> ResumeAutoAfterChoice { get; set; }
        public Func<bool> CanSave { get; set; }

        public PlayScreenControls(UIManager ui, PresentationRuntime runtime, PlaybackRuntimeState state,
            AdvanceInputPoller poller, EllipsisBreathTypewriter typewriter)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _screen = ui.GetUI<PlayScreen>();
            if (_screen == null)
                throw new InvalidOperationException("[Ked UI] PlayScreen을 먼저 등록해야 합니다.");

            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _typewriter = typewriter ?? throw new ArgumentNullException(nameof(typewriter));
            // 다음 면의 첫 앵커보다 먼저 대기한다. 줄 완료·자동 진행·읽음 기록은 마지막 면 뒤에 한 번만 온다.
            _typewriter.RevealHandlers.Insert(0, this);
            _runtime.LineFlow.LineEntering += OnLineEntering;
            _poller = poller;
            if (_poller != null)
            {
                _previousBlock = _poller.InputBlocked;
                _poller.InputBlocked = IsInputBlocked;
            }
        }

        // 툴 시크는 현재 UI 상태만 본다. 폴러의 한 프레임 유예는 키 입력에만 적용한다.
        public Func<bool> BlockLocalInput { get; set; }
        public bool UiOwnsInput => _ui.CurrentRoot != _screen || _ui.HasPanel ||
                                   _screen.IsHudHidden || IsTransitioning?.Invoke() == true;

        private bool IsInputBlocked()
        {
            if (UiOwnsInput || BlockLocalInput?.Invoke() == true || _previousBlock?.Invoke() == true)
                _uiInputFrame = Time.frameCount;

            // 메뉴를 닫은 Enter와 타이틀에서 누른 Space가 대사까지 넘기지 않게 한다.
            if (_uiInputFrame >= Time.frameCount - 1 || _screen.Options.IsShowing) return true;
            if (!_bound) return false;
            if (_readFrame == Time.frameCount) return true;

            if (Input.GetKeyDown(KeyCode.Space))
            {
                _readFrame = Time.frameCount;
                return ReadMore();
            }
            // 이전 면을 다시 읽으면 독자 Auto만 끈다. 일반 대사의 되감기·배속·스킵 키는 계속 받는다.
            var displayed = _runtime.LineFlow.DisplayedLine;
            if (displayed == null || _screen.ReadingPages?.MoreBelow != true || SkipPages) return false;
            if (_state.IsAutoMode) _runtime.Features.ToggleAuto();
            // #auto는 독자 Auto와 독립적으로 Poller.Tick에서 실행된다.
            return displayed.AdvanceMode == LineAdvanceMode.AutoWhenShown;
        }

        /// <summary>Root 표시 직후 호출. 같은 화면에 재진입하는 되감기·장면 전환은 HUD 상태를 보존한다.</summary>
        public void Present(bool entering)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(PlayScreenControls));

            if (!_bound)
            {
                _screen.AdvanceClicked += Advance;
                _screen.AutoClicked += ToggleAuto;
                _screen.SpeedClicked += ToggleSpeed;
                _screen.RollbackClicked += Rollback;
                _screen.HideClicked += HideHud;
                _screen.RestoreClicked += RestoreHud;
                _screen.FoldClicked += ToggleFold;
                _screen.PinClicked += TogglePin;
                _screen.SkipClicked += ToggleSkip;
                _screen.StopClicked += StopPlaybackModes;
                if (_runtime.LineFlow != null)
                    _runtime.LineFlow.LineDisplayed += OnLineDisplayed;
                _bound = true;
            }

            if (entering)
            {
                RestoreHud();
                _quickFolded = true;
                _pinned = false;
            }
            _screen.SetQuickFolded(_quickFolded, _pinned);
            _screen.SetChapterLabel(ChapterLabel?.Invoke());
            RefreshModes();
        }

        public void Unbind()
        {
            if (!_bound)
                return;

            _screen.AdvanceClicked -= Advance;
            _screen.AutoClicked -= ToggleAuto;
            _screen.SpeedClicked -= ToggleSpeed;
            _screen.RollbackClicked -= Rollback;
            _screen.HideClicked -= HideHud;
            _screen.RestoreClicked -= RestoreHud;
            _screen.FoldClicked -= ToggleFold;
            _screen.PinClicked -= TogglePin;
            _screen.SkipClicked -= ToggleSkip;
            _screen.StopClicked -= StopPlaybackModes;
            if (_runtime.LineFlow != null)
                _runtime.LineFlow.LineDisplayed -= OnLineDisplayed;
            _bound = false;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            Unbind();
            _runtime.LineFlow.LineEntering -= OnLineEntering;
            _typewriter.RevealHandlers.Remove(this);
            _typing = null;
            if (_poller != null && _poller.InputBlocked == IsInputBlocked)
                _poller.InputBlocked = _previousBlock;
            _disposed = true;
        }

        private void OnLineEntering(EpisodeLine line, bool normal)
        {
            if (_bound && !_pinned && !_quickFolded)
                ToggleFold();
            _typing = null;
            _pages = null;
            _screen.Stack?.ObserveLine(line.Tags);
            _screen.SetNextMarkerVisible(false);
        }

        void ILineRevealHandler.OnLineDisplayBegin()
        {
            _typing = _runtime.LineFlow.StudioLine;
            _pages = _typing?.LineText == null ? null :
                _typing.LineText == _screen.Dialogue.Line ? _screen.Dialogue.Pages :
                _typing.LineText == _screen.Stack?.Line ? _screen.Stack.Pages : null;
        }

        Awaitable ILineRevealHandler.OnCharacterWillAppear(int index, CancellationToken token)
        {
            if (!_bound || _pages == null || !_pages.IsOverflowing || SkipPages || !_pages.WaitBefore(index))
                return AwaitableTasks.Completed;
            return WaitForPage(_typing, _pages, index, token);
        }

        private bool SkipPages => _state.IsRapidSkipMode || _runtime.Features.SkippingEpisode || _state.IsTimePreview;

        private async Awaitable WaitForPage(LinePresentationContext line, PlayLineScroll pages, int index,
            CancellationToken token)
        {
            try
            {
                while (_bound && ReferenceEquals(line, _typing) && line.Run.IsValid &&
                       line.IsAbandoned?.Invoke() != true && !SkipPages && pages.WaitBefore(index))
                    await Awaitable.NextFrameAsync(token);
            }
            finally
            {
                if (ReferenceEquals(line, _typing) && pages != null) pages.ClearWait();
            }
        }

        void ILineRevealHandler.OnLineDisplayComplete() { }

        private bool ReadMore()
        {
            if (_state.IsRapidSkipMode) _runtime.Features.EndRapidSkip();
            if (_state.IsAutoMode) _runtime.Features.ToggleAuto();
            return _screen.TurnPage(1);
        }

        private void Advance()
        {
            if (!_bound || UiOwnsInput || _screen.Options.IsShowing || _state.IsTimePreview ||
                BlockLocalInput?.Invoke() == true || _readFrame == Time.frameCount) return;
            _readFrame = Time.frameCount;
            if (!ReadMore()) _runtime.AdvanceDispatcher?.DispatchAdvance();
        }
        private void ToggleAuto()
        {
            if (_state.IsRapidSkipMode) _runtime.Features.EndRapidSkip();
            _runtime.Features.ToggleAuto();
        }

        private void ToggleSkip()
        {
            if (UiOwnsInput || _screen.Options.IsShowing || _state.IsTimePreview) return;
            if (_state.IsRapidSkipMode) _runtime.Features.EndRapidSkip();
            else
            {
                _runtime.Features.BeginRapidSkip();
                if (_state.IsRapidSkipMode && _state.IsAutoMode) _runtime.Features.ToggleAuto();
            }
        }

        private void StopPlaybackModes()
        {
            var features = _runtime.Features;
            if (_state.IsRapidSkipMode) features.EndRapidSkip();
            if (_state.IsAutoMode) features.ToggleAuto();
            if (!_state.IsSpeedUpMode) return;
            features.EndSpeedUpMode();
            if (_state.IsSpeedUpMode) features.ToggleSpeedUpMode();
        }

        private void HideHud()
        {
            if (_state.IsRapidSkipMode) _runtime.Features.EndRapidSkip();
            _screen.SetHudHidden(true);
        }
        public void RestoreHud() => _screen.SetHudHidden(false);

        private void ToggleFold()
        {
            _quickFolded = !_quickFolded;
            _pinned = false;
            _screen.SetQuickFolded(_quickFolded, _pinned);
        }

        private void TogglePin()
        {
            if (_quickFolded) return;
            _pinned = !_pinned;
            _screen.SetQuickFolded(false, _pinned);
        }

        public bool TryCloseTray()
        {
            if (_quickFolded || _screen.Options.IsShowing || _screen.IsHudHidden) return false;
            ToggleFold();
            return true;
        }

        // S 키와 같은 동작. 배율은 환경설정이 관리한다.
        private void ToggleSpeed() => _runtime.Features.ToggleSpeedUpMode();

        private async void Rollback()
        {
            try
            {
                // 실행 중인 호스트가 없으면 시크 표적도 남기지 않는다.
                IPlaybackHost host = _runtime.Host;
                if (host?.IsRunning == true && _runtime.Features.RequestRollbackOneStep())
                    await host.RequestReplayAsync();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        private void OnLineDisplayed()
        {
            _screen.SetNextMarkerVisible(true);
            _screen.SetChapterLabel(ChapterLabel?.Invoke());
        }

        // 키보드로 바뀐 자동·배속 상태도 버튼에 반영한다.
        public void RefreshModes()
        {
            if (!_bound || _ui.CurrentRoot != _screen) return;
            bool allowInput = !UiOwnsInput && !_screen.Options.IsShowing && BlockLocalInput?.Invoke() != true;
            _screen.Dialogue.Pages?.AllowInput(allowInput);
            _screen.Stack?.Pages.AllowInput(allowInput);
            _screen.Dialogue.Pages?.RefreshSize();
            _screen.Stack?.RefreshSize();
            var features = _runtime.Features;
            if (_screen.Options.IsShowing)
            {
                // 선택 중에는 IsInputBlocked가 자동 진행도 정지한다. 재개 설정은 이미 켜 둔 자동만 유지한다.
                if (_state.IsAutoMode && ResumeAutoAfterChoice?.Invoke() != true)
                    features.ToggleAuto();
                if (_state.IsRapidSkipMode) features.EndRapidSkip();
                if (!_pinned && !_quickFolded) ToggleFold();
            }
            _screen.SetModes(_state.IsAutoMode, _state.IsSpeedUpMode, _state.PlaybackSettings.speedupModeMultiplier,
                _state.IsRapidSkipMode, OnlyRead?.Invoke() != false);
            // 백로그에는 이전 장면도 남는다. 현재 장면의 롤백 좌표는 첫 줄이 0이다.
            bool canRollback = allowInput && _runtime.Host?.IsRunning == true && !_state.IsTimePreview &&
                               !_runtime.Unit.IsSeeking && _runtime.Unit.LastHistoryIndex > 0;
            _screen.SetQuickAvailability(allowInput && CanSave?.Invoke() == true,
                allowInput && (_state.IsRapidSkipMode || features.AllowRapidSkip?.Invoke() != false),
                canRollback);
        }
    }
}
