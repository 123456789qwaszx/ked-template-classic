using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private double _displayDeadline;
        private FullScreenMode _oldMode;
        private int _oldWidth, _oldHeight;
        private DisplaySettingsPage _displayPage;
        private ClassicDialog _displayConfirmation;

        private const string PendingDisplay = "KedUI.PendingDisplay";

        // 화면 시험 도중 강제 종료되면 다음 실행에서 확인 전의 모드로 돌아간다.
        private static void RestoreInterruptedDisplay()
        {
            if (Application.isEditor || !PlayerPrefs.HasKey(PendingDisplay)) return;
            string[] state = PlayerPrefs.GetString(PendingDisplay).Split(',');
            ClearDisplayTrial();
            if (state.Length == 3 && int.TryParse(state[0], out int width) &&
                int.TryParse(state[1], out int height) && int.TryParse(state[2], out int mode) &&
                width > 0 && height > 0 && System.Enum.IsDefined(typeof(FullScreenMode), mode))
                Screen.SetResolution(width, height, (FullScreenMode)mode);
        }

        private static void ClearDisplayTrial()
        {
            PlayerPrefs.DeleteKey(PendingDisplay);
            PlayerPrefs.Save();
        }

        private void DisplayControls(DisplaySettingsPage page)
        {
            _displayPage = page;
            page.ShowControls(_settings.Tab == SettingsPanel.Tab.Controls);
            // 큰 모니터에서는 남은 후보도 같은 확인 절차를 거친다.
            Bind(page.ChooseSize, T("모든 크기", "All sizes"), () => SelectResolution(page));
            page.ChooseSize.gameObject.SetActive(page.Sizes.Count > 3);
        }

        private void SelectResolution(DisplaySettingsPage page)
        {
            var view = Dialog<ResolutionDialog>(T("창 크기 선택", "Window size"), CloseDialog);
            view.Present(page.Sizes,
                size => { CloseDialog(); page.PreviewWindow(size); },
                () => { CloseDialog(); page.PreviewFullscreen(); },
                CloseDialog);
        }

        private void WatchDisplay()
        {
            if (_displayDeadline > 0 && Time.realtimeSinceStartupAsDouble >= _displayDeadline)
            {
                if (_dialog == _displayConfirmation) CloseDialog();
                CancelDisplayChange();
            }

            if (_displayPage != null && _displayPage.isActiveAndEnabled && _displayPage.ScreenChanged)
                RefreshDisplayPage(_displayPage, Screen.fullScreen);
        }

        private void TryDisplay(int width, int height, bool fullscreen)
        {
            if (Application.isEditor || _displayDeadline > 0) return;
            _oldMode = Screen.fullScreenMode;
            _oldWidth = Screen.width;
            _oldHeight = Screen.height;
            PlayerPrefs.SetString(PendingDisplay, $"{_oldWidth},{_oldHeight},{(int)_oldMode}");
            PlayerPrefs.Save();
            Screen.SetResolution(width, height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            _displayDeadline = Time.realtimeSinceStartupAsDouble + 15;
            Ask(T("변경한 화면을 유지할까요?", "Keep these display settings?"),
                $"{width} × {height}\n" +
                T("15초 안에 확인하지 않으면 원래 화면으로 돌아갑니다.", "The previous display will return in 15 seconds."),
                T("변경 유지", "Keep changes"), () =>
                {
                    if (Time.realtimeSinceStartupAsDouble >= _displayDeadline ||
                        Screen.fullScreen != fullscreen || Screen.width != width || Screen.height != height)
                    {
                        CancelDisplayChange();
                        return;
                    }
                    _displayDeadline = 0;
                    _displayConfirmation = null;
                    ClearDisplayTrial();
                }, CancelDisplayChange);
            _displayConfirmation = _dialog;
        }

        private void CancelDisplayChange()
        {
            if (_displayDeadline <= 0) return;
            _displayDeadline = 0;
            _displayConfirmation = null;
            Screen.SetResolution(_oldWidth, _oldHeight, _oldMode);
            ClearDisplayTrial();
            // 엔진이 변경 요청을 거부한 경우에도 미리보기 후보를 버린다.
            if (!_disposed && _displayPage != null) RefreshDisplayPage(_displayPage, Screen.fullScreen);
        }
    }
}
