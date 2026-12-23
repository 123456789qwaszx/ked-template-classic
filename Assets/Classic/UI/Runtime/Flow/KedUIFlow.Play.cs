namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private readonly PlayScreen _playScreen;
        private PlayScreenControls _controls;

        internal bool TryReplaceDisplayedBody(TMPro.TMP_Text target, string body) =>
            _playScreen.Dialogue.TryReplaceDisplayedBody(target, body);

        private void ConfigurePlay(AdvanceInputPoller inputPoller)
        {
            _controls = new PlayScreenControls(_ui, _runtime, _playbackState, inputPoller, _typewriter)
            {
                ChapterLabel = ChapterLabel,
                OnlyRead = () => OnlyRead,
                CanSave = () => _saves?.CanSave == true,
                BlockLocalInput = () => !UnityEngine.Application.isFocused,
                IsTransitioning = () => _exiting || Blocked || _launcher.IsTransitioning,
            };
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

        private void OpenPlaySave()
        {
            if (_controls.UiOwnsInput || _playScreen.Options.IsShowing || _saves?.CanSave != true) return;
            StopFastForward();
            OpenSave();
        }

        private string ChapterLabel() =>
            _launcher?.CurrentChapter != null
                ? ChapterName(_launcher.CurrentChapter)
                : Text(_example?.NameKey);
    }
}
