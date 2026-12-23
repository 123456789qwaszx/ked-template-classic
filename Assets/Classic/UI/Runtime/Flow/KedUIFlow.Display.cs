using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private double _displayDeadline;
        private FullScreenMode _oldMode;
        private int _oldWidth, _oldHeight;
        private DisplaySettingsPage _displayPage;
        private TMP_Text _displaySize;
        private int _lastWidth, _lastHeight;
        private bool _lastFullscreen;

        private void DisplayControls(DisplaySettingsPage page)
        {
            _displayPage = page;
            var choose = Bind(page.ChooseSize, "", SelectResolution);
            _displaySize = choose.GetComponentInChildren<TMP_Text>(true);
            choose.interactable = !Application.isEditor;
            SetLabel(page, "Shortcut_5", T("메뉴 · 닫기 · 숨김 해제", "Menu / close / restore"));
            page.Shortcuts.text =
                T("D   느리게     T   현재 대사 다시 보기\nL   대화 기록     H   UI 숨기기 · 복원\nF5   저장     F9   불러오기\nPgUp / PgDn   대사 페이지 이동\n우클릭   메뉴 열기 · 닫기",
                  "D   Slow     T   Replay line\nL   Log     H   Hide / show UI\nF5   Save     F9   Load\nPgUp / PgDn   Turn dialogue pages\nRight click   Menu / back");
            _lastWidth = -1;
            WatchDisplay();
        }

        private ClassicDialog _displayConfirmation;

        private void WatchDisplay()
        {
            if (_displayDeadline > 0 && Time.realtimeSinceStartupAsDouble >= _displayDeadline)
            {
                if (_dialog == _displayConfirmation) CloseDialog();
                CancelDisplayChange();
            }
            if (_displayPage == null || !_displayPage.isActiveAndEnabled || _displaySize == null) return;
            if (_lastWidth == Screen.width && _lastHeight == Screen.height && _lastFullscreen == Screen.fullScreen) return;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _lastFullscreen = Screen.fullScreen;
            _displaySize.text = T("해상도", "Resolution") + $"     {_lastWidth} × {_lastHeight}    ›";
            RefreshDisplayPage(_displayPage, _lastFullscreen);
        }

        private void SelectResolution()
        {
            var screen = Screen.currentResolution;
            var sizes = new List<Vector2Int>();
            foreach (var size in new[] { new Vector2Int(960,540), new Vector2Int(1280,720),
                new Vector2Int(1600,900), new Vector2Int(1920,1080), new Vector2Int(2560,1440),
                new Vector2Int(3840,2160) })
                if (size.x <= screen.width && size.y <= screen.height - 48) sizes.Add(size);

            var view = Dialog<ResolutionDialog>(T("창 해상도 선택", "Window resolution"), CloseDialog);
            view.Present(sizes,
                size => { CloseDialog(); TryDisplay(size.x, size.y, false); },
                () => { CloseDialog(); HandleWindowModeClicked(true); },
                CloseDialog);
        }

        private void TryDisplay(int width, int height, bool fullscreen)
        {
            if (Application.isEditor || _displayDeadline > 0) return;
            _oldMode = Screen.fullScreenMode;
            _oldWidth = Screen.width;
            _oldHeight = Screen.height;
            Screen.SetResolution(width, height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            _displayDeadline = Time.realtimeSinceStartupAsDouble + 15;
            Ask(T("변경한 화면을 유지할까요?", "Keep these display settings?"),
                T("15초 동안 확인하지 않으면 원래 화면으로 돌아갑니다.", "The previous display will return in 15 seconds."),
                T("변경 유지", "Keep changes"), () => { _displayDeadline = 0; _displayConfirmation = null; }, CancelDisplayChange);
            _displayConfirmation = _dialog;
        }

        private void CancelDisplayChange()
        {
            if (_displayDeadline <= 0) return;
            _displayDeadline = 0;
            _displayConfirmation = null;
            Screen.SetResolution(_oldWidth, _oldHeight, _oldMode);
        }

        private void ToggleOption(Button b, string label, bool state, System.Action<bool> apply)
        {
            string Caption() => label + "    " + (state ? T("켜짐", "On") : T("꺼짐", "Off"));
            Bind(b, Caption(), () =>
            {
                state = !state;
                apply(state);
                SettingsValues.Store();
                b.GetComponentInChildren<TMP_Text>().text = Caption();
            });
        }
    }
}
