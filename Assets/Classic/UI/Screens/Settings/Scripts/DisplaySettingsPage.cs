using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>화면과 조작은 같은 Page의 두 탭이다. 화면은 후보를 미리 보고 적용을 눌러야 실제로 전환한다.</summary>
    [UIViewKey("Ked.DisplaySettingsPage")]
    public sealed class DisplaySettingsPage : UIPage<DisplaySettingsPage.Refs>, ILocalizedView
    {
        [SerializeField] private Button chooseSize;
        [SerializeField] private TMP_Text shortcuts;

        public enum Refs
        {
            DisplayRoot, ControlsRoot,
            ModeTitle, Windowed, WindowedLabel, Fullscreen, FullscreenLabel,
            SizeTitle, Size0, Size1, Size2, ApplySize,
            ScreenPreviewTitle, CurrentSize, DesktopArt, WindowPreview, WindowArt, PreviewMode, PreviewNote,
            KeysTitle, KeyGroup0, KeyGroup1, KeyGroup2,
            KeyRow0, KeyRow1, KeyRow2, KeyRow3, KeyRow4, KeyRow5, KeyRow6,
            KeyLabel0, KeyLabel1, KeyLabel2, KeyLabel3, KeyLabel4, KeyLabel5, KeyLabel6,
            ActionDetailTitle, CurrentKey, PreviousKey, NextKey, KeyHelp
        }

        public sealed class Model
        {
            public bool Fullscreen;
        }

        public event Action<int, int, bool> DisplayRequested;
        public Button ChooseSize => chooseSize;
        public IReadOnlyList<Vector2Int> Sizes => _sizes;
        public bool ScreenChanged => _actual.x != Screen.width || _actual.y != Screen.height ||
            _fullscreen != Screen.fullScreen;
        public Selectable FirstSelectable => _controls ? _groups[0]?.Button : _windowed?.Button;

        private readonly List<Vector2Int> _sizes = new();
        private static readonly int[] Widths = { 960, 1280, 1600, 1920, 2560, 3840 };
        private readonly KedButton[] _windows = new KedButton[3];
        private readonly KedButton[] _groups = new KedButton[3];
        private readonly KedButton[] _rows = new KedButton[7];
        private KedButton _windowed, _full, _apply, _previous, _next;
        private Vector2Int _actual, _desktop, _window;
        private bool _fullscreen, _previewFull, _controls, _english;
        private int _guideGroup, _guideIndex;

        private string T(string ko, string en) => _english ? en : ko;

        private KedButton Bind(Refs id, Action clicked)
        {
            var button = View.Button(id);
            KedUIUtil.OnClick(button, clicked);
            return button.GetComponent<KedButton>();
        }

        protected override void OnInitialize()
        {
            _windowed = Bind(Refs.Windowed, () => PreviewWindow(_window));
            _full = Bind(Refs.Fullscreen, PreviewFullscreen);
            _apply = Bind(Refs.ApplySize, () =>
            {
                var size = _previewFull ? _desktop : _window;
                DisplayRequested?.Invoke(size.x, size.y, _previewFull);
            });
            for (int i = 0; i < _windows.Length; ++i)
            {
                int index = i;
                _windows[i] = Bind(Refs.Size0 + i, () => PreviewWindow(_sizes[index]));
            }

            for (int i = 0; i < _groups.Length; ++i)
            {
                int index = i;
                _groups[i] = Bind(Refs.KeyGroup0 + i, () => SelectAction(index, 0));
            }
            for (int i = 0; i < _rows.Length; ++i)
            {
                int index = i;
                _rows[i] = Bind(Refs.KeyRow0 + i, () => SelectAction(_guideGroup, index));
            }
            _previous = Bind(Refs.PreviousKey, () => ChangeAction(-1));
            _next = Bind(Refs.NextKey, () => ChangeAction(1));
        }

        public void ShowControls(bool controls)
        {
            _controls = controls;
            KedUIUtil.SetActive(View.Rect(Refs.DisplayRoot), !controls);
            KedUIUtil.SetActive(View.Rect(Refs.ControlsRoot), controls);
            if (controls) DrawGuide();
        }

        public void Relocalize(Localizer localizer)
        {
            EnsureInitialized();
            _english = localizer.Locale == "en-US";
            View.Text(Refs.ModeTitle).text = T("화면 모드", "Display mode");
            View.Text(Refs.SizeTitle).text = T("창 크기", "Window size");
            View.Text(Refs.ScreenPreviewTitle).text = T("화면 미리보기", "Preview");
            View.Text(Refs.KeysTitle).text = T("단축키", "Shortcuts");
            View.Text(Refs.KeyHelp).text = T("항목을 선택하면 사용법을 볼 수 있습니다.", "Select an action to see how it works.");
            _groups[0].SetLabel(T("읽기와 재생", "Reading"));
            _groups[1].SetLabel(T("저장과 기록", "Save & history"));
            _groups[2].SetLabel(T("기본 조작", "Basic controls"));
            _previous.SetLabel(T("이전 항목", "Previous"));
            _next.SetLabel(T("다음 항목", "Next"));
            DrawGuide();
            if (_actual.x > 0) DrawDisplay();
        }

        public void SetPreview(Sprite sprite)
        {
            foreach (var id in new[] { Refs.DesktopArt, Refs.WindowArt })
            {
                var art = View.Image(id);
                art.sprite = sprite;
                art.preserveAspect = id == Refs.WindowArt;
                art.enabled = sprite != null;
            }
        }

        public void Present(Model model)
        {
            _actual = new Vector2Int(Screen.width, Screen.height);
            _fullscreen = _previewFull = model.Fullscreen;
            var resolution = Screen.currentResolution;
            _desktop = new Vector2Int(resolution.width, resolution.height);
            if (_desktop.x == 0 || _desktop.y == 0) _desktop = _actual;

            _sizes.Clear();
            foreach (int width in Widths)
            {
                var size = new Vector2Int(width, width * 9 / 16);
                if (size.x <= _desktop.x && size.y <= _desktop.y - 48) _sizes.Add(size);
            }
            if (_sizes.Count == 0)
            {
                int height = Mathf.Max(1, Mathf.Min(_desktop.y - 48, _desktop.x * 9 / 16));
                _sizes.Add(new Vector2Int(height * 16 / 9, height));
            }

            _window = _fullscreen ? _sizes[Math.Min(1, _sizes.Count - 1)] : _actual;
            chooseSize.gameObject.SetActive(_sizes.Count > _windows.Length);
            DrawDisplay();
        }

        public void PreviewWindow(Vector2Int size)
        {
            _previewFull = false;
            _window = size;
            DrawDisplay();
        }

        public void PreviewFullscreen()
        {
            _previewFull = true;
            DrawDisplay();
        }

        private static string Dimensions(Vector2Int size) => $"{size.x} × {size.y}";

        private void DrawDisplay()
        {
            _windowed.SetSelectedLook(!_previewFull);
            _full.SetSelectedLook(_previewFull);
            for (int i = 0; i < _windows.Length; ++i)
            {
                _windows[i].SetVisible(i < _sizes.Count);
                if (i >= _sizes.Count) continue;
                _windows[i].SetLabel(Dimensions(_sizes[i]));
                _windows[i].SetSelectedLook(!_previewFull && _window == _sizes[i]);
            }

            var size = _previewFull ? _desktop : _window;
            bool changed = _previewFull != _fullscreen || size != _actual;
            _apply.SetInteractable(changed && !Application.isEditor);
            _apply.SetLabel(changed ? T("화면 변경", "Apply display") : T("현재 화면 사용 중", "In use"));
            View.Text(Refs.CurrentSize).text = T("현재   ", "Current   ") + Dimensions(_actual);
            string mode = _previewFull ? T("전체 화면", "Fullscreen") : T("창 모드", "Windowed");
            View.Text(Refs.PreviewMode).text = mode + " · " + Dimensions(size);
            View.Text(Refs.PreviewNote).text = Application.isEditor
                ? T("유니티 에디터에서는 미리보기만 지원합니다.", "Preview only in the Unity Editor.")
                : changed ? T("화면 변경을 누른 뒤 15초 안에 확인하세요.", "Apply, then confirm within 15 seconds.")
                          : T("화면 모드나 창 크기를 선택하세요.", "Choose a mode or window size.");

            var frame = View.Rect(Refs.WindowPreview);
            // 16:9가 아닌 모니터와 사용자 지정 창에서도 실제 창의 가로세로 비율을 유지한다.
            var area = ((RectTransform)frame.parent).rect.size;
            if (area.x <= 0f || area.y <= 0f || size.x <= 0 || size.y <= 0) return;
            float scale = Mathf.Min(area.x / Mathf.Max(size.x, _desktop.x),
                area.y / Mathf.Max(size.y, _desktop.y));
            Vector2 inset = new Vector2(1f - size.x * scale / area.x, 1f - size.y * scale / area.y) * .5f;
            frame.anchorMin = inset;
            frame.anchorMax = Vector2.one - inset;
        }

        private void ChangeAction(int step)
        {
            int commands = Guide[_guideGroup].Length;
            SelectAction(_guideGroup, (_guideIndex + step + commands) % commands);
        }

        private void SelectAction(int group, int index)
        {
            _guideGroup = group;
            _guideIndex = index;
            DrawGuide();
        }

        private void DrawGuide()
        {
            var actions = Guide[_guideGroup];
            for (int i = 0; i < _groups.Length; ++i)
                _groups[i].SetSelectedLook(i == _guideGroup);
            for (int i = 0; i < _rows.Length; ++i)
            {
                _rows[i].SetVisible(i < actions.Length);
                if (i >= actions.Length) continue;
                _rows[i].SetSelectedLook(i == _guideIndex);
                _rows[i].SetLabel(T(actions[i].Title, actions[i].TitleEn));
                View.Text(Refs.KeyLabel0 + i).text = KeyCaption(actions[i].Key);
            }
            var current = actions[_guideIndex];
            View.Text(Refs.ActionDetailTitle).text = T(current.Title, current.TitleEn);
            View.Text(Refs.CurrentKey).text = KeyCaption(current.Key);
            shortcuts.text = T(current.Description, current.DescriptionEn);
        }

        private string KeyCaption(string key) => key switch
        {
            "방향키" => T(key, "Arrows"),
            "왼쪽 클릭" => T(key, "Left click"),
            "우클릭" => T(key, "Right click"),
            "휠" => T(key, "Wheel"),
            _ => key
        };

        // 장면의 AdvanceInputBindings와 Classic 전용 단축키를 함께 설명한다.
        private readonly struct Shortcut
        {
            public readonly string Key, Title, TitleEn, Description, DescriptionEn;

            public Shortcut(string key, string title, string titleEn, string description, string descriptionEn)
            {
                Key = key;
                Title = title;
                TitleEn = titleEn;
                Description = description;
                DescriptionEn = descriptionEn;
            }
        }

        private static readonly Shortcut[][] Guide =
        {
            new Shortcut[]
            {
                new("Space", "다음 대사", "Next line",
                    "출력 중에는 현재 대사를 완성합니다. 한 번 더 누르면 다음 대사로 넘어갑니다. 선택지에서는 답을 고르지 않습니다.",
                    "Finish revealing the line. Press again to advance. Space does not select a choice."),
                new("A", "자동 진행", "Auto mode",
                    "자동 진행을 켜거나 끕니다. 다음 대사까지 기다리는 시간은 재생 탭에서 조절합니다.",
                    "Toggle automatic reading. Adjust the delay before the next line in Playback."),
                new("S", "빠른 재생", "Fast playback",
                    "재생 탭에서 정한 배율로 대사와 연출을 재생합니다. 다시 누르면 원래 속도로 돌아옵니다.",
                    "Speed up text and effects at the rate set in Playback. Press again for normal speed."),
                new("D", "느리게", "Slow playback",
                    "누를 때마다 0.5배, 0.25배, 보통 속도 순으로 바뀝니다.",
                    "Cycle between half, quarter and normal speed."),
                new("Ctrl", "스킵", "Skip",
                    "누르고 있는 동안 대사를 건너뜁니다. 읽은 대사만 넘길지는 재생 탭에서 정합니다.",
                    "Hold to skip lines. Choose whether to skip only read lines in Playback."),
                new("L", "대화 기록", "Dialogue log",
                    "지금까지 읽은 대사를 확인합니다. 돌아갈 수 있는 줄에는 되감기 버튼이 표시됩니다.",
                    "Review previous dialogue. Rewind is available on lines you can return to."),
                new("H", "화면 숨기기", "Hide interface",
                    "글과 버튼을 감춥니다. 다시 누르거나 화면을 클릭하면 원래 대사로 돌아옵니다.",
                    "Hide text and controls. Press again or click the scene to restore them.")
            },
            new Shortcut[]
            {
                new("F5", "저장", "Save",
                    "수동 저장 화면을 엽니다. 저장할 칸을 선택해 현재 장면을 남깁니다.",
                    "Open the save screen and choose a slot to store the current scene."),
                new("F6", "빠른 저장", "Quick save",
                    "처음 한 번 확인한 뒤부터는 빠른 기록 한 칸을 바로 교체합니다. 수동 기록은 유지됩니다.",
                    "After the first confirmation, replace the quick save. Manual slots are kept."),
                new("F8", "빠른 불러오기", "Quick load",
                    "빠른 기록을 확인하고 불러옵니다. 기록이 비어 있으면 현재 장면에 머뭅니다.",
                    "Confirm and open the quick save. An empty quick slot keeps you here."),
                new("F9", "불러오기", "Load",
                    "불러오기 화면에서 저장한 장면을 골라 이어 읽습니다.",
                    "Open the load screen to continue from a saved scene."),
                new("R", "한 줄 되감기", "Rewind one line",
                    "같은 장면의 이전 대사로 돌아갑니다. 장면의 첫 줄에서는 되감을 수 없습니다.",
                    "Return to the previous line within this scene. The first line has no earlier line."),
                new("T", "현재 대사 다시 보기", "Replay line",
                    "지금 줄의 연출과 대사를 처음부터 다시 봅니다.",
                    "Replay the current line and its effects from the start."),
                new("PgUp / PgDn", "이전 면과 다음 면", "Previous / next",
                    "긴 대사의 앞뒤 면을 읽거나 저장 목록의 페이지를 넘깁니다.",
                    "Turn pages in long dialogue or the save list.")
            },
            new Shortcut[]
            {
                new("Enter", "결정", "Confirm",
                    "강조된 버튼을 누르거나 선택지의 답을 확정합니다.",
                    "Activate the focused control or confirm a choice."),
                new("Esc", "메뉴와 뒤로", "Menu and back",
                    "열린 창을 한 단계씩 닫습니다. 본문에서는 메뉴를 엽니다.",
                    "Go back one layer or open the menu while reading."),
                new("Tab", "그룹 이동", "Change group",
                    "설정에서 다음 조작 그룹으로 이동합니다. Shift를 함께 누르면 반대로 이동합니다.",
                    "In Settings, go to the next group of controls. Hold Shift to go back."),
                new("방향키", "항목 이동", "Navigate",
                    "버튼과 선택지 사이를 이동합니다. 슬라이더에서는 좌우로 값을 조절합니다.",
                    "Move between controls or choices. Use left and right to adjust a slider."),
                new("왼쪽 클릭", "진행과 결정", "Advance and select",
                    "본문을 누르면 대사가 진행됩니다. 선택지를 누르면 해당 답을 고릅니다.",
                    "Click the scene to advance, or click a choice to select it."),
                new("우클릭", "메뉴와 뒤로", "Menu and back",
                    "본문에서 메뉴를 열거나 지금 보고 있는 창을 닫습니다.",
                    "Open the menu while reading or close the current panel."),
                new("휠", "스크롤", "Scroll",
                    "긴 대사나 대화 기록에 포인터를 올리고 휠을 굴려 앞뒤 내용을 확인합니다.",
                    "Scroll over a long line or the dialogue log to review more text.")
            }
        };
    }
}
