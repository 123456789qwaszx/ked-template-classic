using System;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 02 대화 · 03 선택지. UIPF Root — 재생 중에 Root 층을 차지하는 투명한 화면이다. 무대(캐릭터·배경)는 아래 캔버스의
    /// 연출 무대가 그리고, 이 화면은 그 위에 퀵메뉴·대사창·선택지를 얹는다(시안: "실제 캐릭터·배경은 기존 Stage가 표시").
    ///
    /// 층(아래 → 위):
    ///   AdvanceArea   — 화면 아무 데나 누르면 다음 대사(진행 버튼). 대사창은 입력을 받지 않아 클릭이 여기로 온다.
    ///   HudRoot       — 숨기기로 통째로 감추는 층. 쌓이는 글·메신저(맨 아래) · 꼬리표·퀵메뉴·대사창·선택지.
    ///   RestoreArea   — 숨긴 동안만 켜진다. 누르면 다시 보인다(진행하지 않는다).
    ///
    /// 대사창과 선택지 상자는 UI 쪽 부품(PlayDialogueBox · PlayOptionsBox)으로 내준다. 이 화면은 재생 런타임을 모르고,
    /// 재생 계약은 이 템플릿의 Playback의 KedDialogueBoxView · KedOptionsBoxView에서 연결한다.
    /// </summary>
    [UIViewKey("Ked.PlayScreen")]
    public sealed class PlayScreen : UIRoot<PlayScreen.Refs>, ILocalizedView
    {
        public enum Refs
        {
            SafeAreaRoot,
            AdvanceArea,

            HudRoot,
            TopGradient,
            ChapterTag,
            ChapterTagText,

            // 퀵메뉴의 크기와 배치는 모두 프리팹에서 정한다.
            QuickMenu,
            QuickBar,
            Quick_auto,
            Quick_autoBase,
            Quick_autoIcon,
            QuickLabel_auto,
            Quick_speed,
            Quick_speedBase,
            Quick_speedIcon,
            QuickLabel_speed,
            Quick_rollback,
            Quick_rollbackBase,
            Quick_rollbackIcon,
            QuickLabel_rollback,
            Quick_backlog,
            Quick_backlogBase,
            Quick_backlogIcon,
            QuickLabel_backlog,
            Quick_hide_ui,
            Quick_hide_uiBase,
            Quick_hide_uiIcon,
            QuickLabel_hide_ui,
            QuickFold,
            QuickFoldBase,
            QuickFoldIcon,
            Quick_menu,
            Quick_menuBase,
            Quick_menuIcon,
            QuickLabel_menu,
            QuickLabel_fold,
            QuickClose,
            QuickPin,
            QuickPinIcon,
            QuickLabel_pin,
            QuickPause,
            QuickDetail_speed,
            Quick_skip,
            Quick_skipIcon,
            QuickLabel_skip,
            QuickDetail_skip,
            Quick_save,
            QuickLabel_save,
            QuickStop,
            QuickLabel_stop,

            DialogueFrame,
            DialogueBox,
            PortraitMask,
            SpeakerPlate,
            Speaker,
            DialogueTextViewport,
            DialogueText,
            DialogueScrollThumb,
            DialogueMoreMarker,
            DialogueTextInput,
            NextMarker,
            AdvanceHintPlate,
            AdvanceHint,

            // 판 없는 대사(틀 Rule) — 글 뒤의 그늘과 이름 아래의 가는 선.
            DialogueShade,
            DialogueRule,

            OptionsRoot,
            ChoiceDim,
            OptionsContainer,

            // 쌓이는 글 — 대사창 없이 왼쪽 위에 쌓이는 글(앞 줄들 · 지금 줄).
            StackRoot,
            StackDim,
            StackFalloff,
            StackPrevious,
            StackLine,

            // 메신저 — 바탕 막 · 틀(머리글 · 구분선 · 목록 창) · 한 줄과 초상의 본.
            MessengerRoot,
            MessengerDim,
            MessengerFrame,
            MessengerHeaderAvatar,
            MessengerTitle,
            MessengerStatus,
            MessengerViewport,
            MessengerRowTemplate,
            MessengerAvatarTemplate,

            RestoreArea,
            RestoreHint,
        }

        public event Action AdvanceClicked;
        public event Action AutoClicked;
        public event Action SpeedClicked;
        public event Action RollbackClicked;
        public event Action BacklogClicked;
        public event Action HideClicked;
        public event Action FoldClicked;
        public event Action PinClicked;
        public event Action SkipClicked;
        public event Action StopClicked;
        public event Action SaveClicked;
        public event Action MenuClicked;
        public event Action RestoreClicked;

        private PlayDialogueBox _dialogueBox;
        private PlayOptionsBox _optionsBox;
        private PlayStackPanel _stack;
        private PlayMessengerPanel _messenger;
        private bool _folded = true, _pinned, _auto, _speedUp, _skipping, _onlyRead = true;
        private float _multiplier = -1f;
        private bool _lineReady;
        private bool _hudHidden;
        private GameObject _focusBeforeHide;
        private GameObject _lastOption;
        private string _chapterLabel;
        private Localizer _texts;

        public PlayDialogueBox Dialogue
        {
            get
            {
                EnsureInitialized();
                return _dialogueBox;
            }
        }

        public PlayOptionsBox Options
        {
            get
            {
                EnsureInitialized();
                return _optionsBox;
            }
        }

        /// <summary>쌓이는 글. 프리팹에 그 칸(StackRoot)이 없으면 null이다 — 빌더로 다시 굽기 전의 프리팹.</summary>
        public PlayStackPanel Stack
        {
            get
            {
                EnsureInitialized();
                return _stack;
            }
        }

        /// <summary>메신저 패널. 프리팹에 그 칸(MessengerRoot)이 없으면 null이다 — 빌더로 다시 굽기 전의 프리팹.</summary>
        public PlayMessengerPanel Messenger
        {
            get
            {
                EnsureInitialized();
                return _messenger;
            }
        }

        public bool IsHudHidden => _hudHidden;

        protected override void OnInitialize()
        {
            // 대사창 틀을 챕터 표지 · 퀵메뉴보다 뒤에 그린다 — 틀 안에 서는 화면 크기의 층(자막의 띠 · 메신저의 바탕 같은 것)이
            // 조작 버튼을 덮지 않게 한다. 선택지 위에는 메뉴 진입 버튼만 남긴다.
            RectTransform chapterTag = View.Rect(Refs.ChapterTag);
            RectTransform dialogueFrame = View.Rect(Refs.DialogueFrame);

            if (chapterTag != null && dialogueFrame != null && dialogueFrame.parent == chapterTag.parent)
                dialogueFrame.SetSiblingIndex(chapterTag.GetSiblingIndex());

            _dialogueBox = new PlayDialogueBox(
                View.Rect(Refs.DialogueFrame),
                View.CanvasGroup(Refs.DialogueFrame),
                View.Image(Refs.DialogueBox),
                View.Rect(Refs.SpeakerPlate),
                View.Text(Refs.DialogueText),
                View.Text(Refs.Speaker),
                View.Rect(Refs.NextMarker) != null ? View.Rect(Refs.NextMarker).gameObject : null,
                View.Rect(Refs.DialogueRule) != null ? View.Rect(Refs.DialogueRule).gameObject : null,
                View.Rect(Refs.DialogueShade) != null ? View.Rect(Refs.DialogueShade).gameObject : null);
            _dialogueBox.BindPortraitMask(View.Rect(Refs.PortraitMask));
            _dialogueBox.BindLineScroll(
                View.Rect(Refs.DialogueTextViewport),
                View.Rect(Refs.DialogueTextInput),
                View.Rect(Refs.DialogueScrollThumb),
                View.Rect(Refs.DialogueMoreMarker),
                View.Rect(Refs.AdvanceArea) != null ? View.Rect(Refs.AdvanceArea).gameObject : null);

            _optionsBox = new PlayOptionsBox(
                View.Rect(Refs.OptionsRoot),
                View.CanvasGroup(Refs.OptionsRoot),
                View.Rect(Refs.OptionsContainer));

            if (View.Rect(Refs.StackRoot) != null)
            {
                _stack = new PlayStackPanel(
                    View.Rect(Refs.StackRoot),
                    View.CanvasGroup(Refs.StackRoot),
                    View.Text(Refs.StackPrevious),
                    View.Text(Refs.StackLine),
                    View.Button(Refs.AdvanceArea)?.gameObject);
            }

            if (View.Rect(Refs.MessengerRoot) != null)
            {
                _messenger = new PlayMessengerPanel(
                    this,
                    View.Rect(Refs.MessengerRoot),
                    View.CanvasGroup(Refs.MessengerRoot),
                    View.Image(Refs.MessengerDim),
                    View.Rect(Refs.MessengerFrame),
                    View.Rect(Refs.MessengerViewport),
                    View.Component<PlayMessengerAvatar>(Refs.MessengerHeaderAvatar),
                    View.Text(Refs.MessengerTitle),
                    View.Text(Refs.MessengerStatus),
                    View.Component<PlayMessengerRow>(Refs.MessengerRowTemplate),
                    View.Component<PlayMessengerAvatar>(Refs.MessengerAvatarTemplate));
            }

            _optionsBox.VisibilityChanged += visible =>
            {
                if (!visible) _lastOption = null;
                RefreshTray();
            };

            KedUIUtil.OnClick(View.Button(Refs.AdvanceArea), () => AdvanceClicked?.Invoke());
            BindQuick(Refs.Quick_auto, () => AutoClicked?.Invoke());
            BindQuick(Refs.Quick_speed, () => SpeedClicked?.Invoke());
            BindQuick(Refs.Quick_rollback, () => RollbackClicked?.Invoke());
            BindQuick(Refs.Quick_backlog, () => BacklogClicked?.Invoke());
            BindQuick(Refs.Quick_hide_ui, () => HideClicked?.Invoke());
            BindQuick(Refs.QuickFold, () => FoldClicked?.Invoke());
            BindQuick(Refs.QuickClose, () => FoldClicked?.Invoke());
            BindQuick(Refs.QuickPin, () => PinClicked?.Invoke());
            BindQuick(Refs.Quick_skip, () => SkipClicked?.Invoke());
            BindQuick(Refs.QuickStop, () => StopClicked?.Invoke());
            BindQuick(Refs.Quick_save, () => SaveClicked?.Invoke());
            BindQuick(Refs.Quick_menu, () => MenuClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.RestoreArea), () => RestoreClicked?.Invoke());

            // 선택지 항목은 앱(재생 쪽)이 만든다. 붙는 대로 글자를 테마(사용자 글자 크기)에 등록한다.
            KedChildWatcher watcher = View.Component<KedChildWatcher>(Refs.OptionsContainer);
            if (watcher != null)
                watcher.ChildrenChanged += RegisterOptionTexts;

            // 처음에는 대사창·선택지·쌓이는 글·메신저 모두 감춘 상태 — 앱(재생 쪽)이 보인다.
            _stack?.SetVisibleImmediate(false);
            _messenger?.SetVisibleImmediate(false);
            _dialogueBox.SetVisibleImmediate(false);
            _dialogueBox.SetNextMarkerVisible(false);
            _optionsBox.SetVisibleImmediate(false);
            _optionsBox.SetInputEnabled(false);

            SetHudHidden(false);
            RefreshTray();
        }

        protected override void OnPresented(in UIAppliedTheme theme)
        {
            // 대사·이름 크기는 레이아웃(연출 프리셋) × 사용자 글자 크기. 레이아웃을 따르는 글자라 Styled에 넣지 않고 여기서 곱한다.
            _dialogueBox?.RefreshProjectDialogue();
            _dialogueBox?.SetTextScale(theme.TextScale);
            _stack?.SetTextScale(theme.TextScale);
            _optionsBox?.RefreshLayout();
        }

        public void Relocalize(Localizer localizer)
        {
            _texts = localizer;
            RedrawChapterTag();
            RedrawTray();
        }

        public void SetModes(bool auto, bool speedUp, float multiplier, bool skipping, bool onlyRead)
        {
            if (_auto == auto && _speedUp == speedUp && _skipping == skipping &&
                _onlyRead == onlyRead && Mathf.Approximately(_multiplier, multiplier)) return;
            _auto = auto;
            _speedUp = speedUp;
            _multiplier = multiplier;
            _skipping = skipping;
            _onlyRead = onlyRead;
            RedrawTray();
        }

        public void SetQuickFolded(bool folded, bool pinned)
        {
            _folded = folded;
            _pinned = pinned;
            RedrawTray();
        }

        public void SetQuickAvailability(bool canSave, bool canSkip, bool canRollback)
        {
            void Enable(Refs key, bool on)
            {
                var button = View.Button(key);
                if (button != null && button.interactable != on) button.interactable = on;
            }
            Enable(Refs.Quick_save, canSave);
            Enable(Refs.Quick_skip, canSkip);
            Enable(Refs.Quick_rollback, canRollback);
            ShowAdvanceHint();
        }

        public void SetHudHidden(bool hidden)
        {
            bool changed = hidden != _hudHidden;
            _hudHidden = hidden;
            _dialogueBox?.Pages?.AllowInput(!hidden);
            _stack?.Pages.AllowInput(!hidden);

            // 숨길 때 포커스(재생 쪽이 고른 선택지일 수 있다)를 기억했다가 다시 보일 때 돌려준다.
            if (changed && hidden)
                _focusBeforeHide = KedUIUtil.CurrentFocus();

            KedUIUtil.SetCanvasGroup(View.CanvasGroup(Refs.HudRoot), visible: !hidden, interactive: !hidden);

            Button restore = View.Button(Refs.RestoreArea);
            if (restore != null)
                KedUIUtil.SetActive(restore, hidden);

            // 숨긴 동안은 되살리기 영역을 고른다 — Space · Enter(Submit)도 클릭과 같은 RestoreClicked로 온다.
            if (hidden)
            {
                KedUIUtil.Focus(restore);
            }
            else if (changed)
            {
                if (!KedUIUtil.TryFocus(_focusBeforeHide))
                    RestoreFocus();

                _focusBeforeHide = null;
            }
        }

        internal void RememberOption(CustomOptionItem item) => _lastOption = item.gameObject;

        /// <summary>선택지의 마지막 포커스를 복구한다. 해당 항목이 사라졌거나 잠겼으면 첫 선택 가능 항목으로 돌아간다.</summary>
        public void RestoreFocus()
        {
            CanvasGroup options = View.CanvasGroup(Refs.OptionsRoot);
            RectTransform container = View.Rect(Refs.OptionsContainer);

            if (options != null && options.alpha > 0f && options.interactable && container != null)
            {
                if (_lastOption != null && _lastOption.transform.IsChildOf(container) && KedUIUtil.TryFocus(_lastOption))
                    return;

                foreach (Selectable item in container.GetComponentsInChildren<Selectable>())
                {
                    if (KedUIUtil.TryFocus(item.gameObject))
                        return;
                }
            }

            KedUIUtil.ClearFocus();
        }

        public void SetChapterLabel(string label)
        {
            _chapterLabel = label;
            RedrawChapterTag();
        }

        internal PlayLineScroll ReadingPages => _stack?.Pages.IsShown == true ? _stack.Pages : _dialogueBox?.Pages;

        public bool CanSaveReadingPage => ReadingPages?.MoreBelow != true;
        public bool TurnPage(int direction) => ReadingPages?.Turn(direction) == true;

        public void SetNextMarkerVisible(bool visible)
        {
            _lineReady = visible;
            ShowAdvanceHint();
            RefreshMarkers();
        }

        private void ShowAdvanceHint()
        {
            // 자막과 메신저에는 대화창 전용 키 안내를 겹치지 않는다.
            bool reader = _stack?.Pages.IsShown == true ||
                (_dialogueBox.Group.alpha > 0f && View.Image(Refs.DialogueBox).enabled);
            KedUIUtil.SetActive(View.Rect(Refs.AdvanceHintPlate),
                reader && _lineReady && _folded && !_optionsBox.IsShowing && ReadingPages?.MoreBelow != true);
        }

        private void RefreshMarkers()
        {
            bool visible = _lineReady && !_optionsBox.IsShowing;
            _dialogueBox?.SetNextMarkerVisible(visible && _stack?.Pages.IsShown != true);
            _stack?.Pages.SetCompleted(visible && _stack.Pages.IsShown);
        }

        public void SetDialogueOpacity(float opacity) => _dialogueBox?.SetOpacity(opacity);

        public void SetNarrationShade(float value)
        {
            EnsureInitialized();
            View.Image(Refs.StackDim).canvasRenderer.SetAlpha(value);
            View.Image(Refs.StackFalloff).canvasRenderer.SetAlpha(value);
        }

        public void SetReadingOutline(bool on)
        {
            EnsureInitialized();
            SetOutline(View.Text(Refs.DialogueText), on);
            SetOutline(View.Text(Refs.StackLine), on);
            SetOutline(View.Text(Refs.StackPrevious), on);
        }

        // 본문과 설정 미리보기가 같은 효과를 쓴다. 끌 때는 프리팹에 지정한 재질 설정을 복원한다.
        private sealed class OutlineDefaults
        {
            public float Width;
            public Color32 Color;
            public bool Enabled;
        }

        private static readonly ConditionalWeakTable<TMP_Text, OutlineDefaults> Outlines = new();
        private const string OutlineKeyword = "OUTLINE_ON";

        public static void SetOutline(TMP_Text text, bool on)
        {
            if (text == null || text.fontSharedMaterial == null || !text.fontSharedMaterial.HasProperty("_OutlineWidth"))
                return;
            if (on)
            {
                if (!Outlines.TryGetValue(text, out _))
                {
                    // fontMaterial은 이 글자 전용 인스턴스다. Mobile SDF는 키워드도 켜야 외곽선을 그린다.
                    Material material = text.fontMaterial;
                    Outlines.Add(text, new OutlineDefaults
                    {
                        Width = text.outlineWidth,
                        Color = text.outlineColor,
                        Enabled = material.IsKeywordEnabled(OutlineKeyword)
                    });
                    material.EnableKeyword(OutlineKeyword);
                    text.outlineWidth = .12f;
                }
                RefreshOutlineColor(text);
            }
            else if (Outlines.TryGetValue(text, out var original))
            {
                if (!original.Enabled) text.fontMaterial.DisableKeyword(OutlineKeyword);
                text.outlineWidth = original.Width;
                text.outlineColor = original.Color;
                Outlines.Remove(text);
            }
        }

        internal static void RefreshOutlineColor(TMP_Text text)
        {
            if (Outlines.TryGetValue(text, out _))
                text.outlineColor = text.color.grayscale < .55f
                    ? new Color32(255, 255, 255, 245) : new Color32(6, 27, 64, 245);
        }

        private void RedrawChapterTag()
        {
            // 기본 프리팹에서는 챕터명은 메뉴에만 보인다.
            KedUIUtil.SetText(View.Text(Refs.ChapterTagText), _chapterLabel);
        }

        private void RefreshTray()
        {
            bool choice = _optionsBox.IsShowing;
            KedUIUtil.SetActive(View.Rect(Refs.QuickFold), !choice && _folded);
            KedUIUtil.SetActive(View.Rect(Refs.QuickClose), !choice && !_folded);
            KedUIUtil.SetActive(View.Rect(Refs.QuickBar), !choice && !_folded);
            KedUIUtil.SetActive(View.Rect(Refs.QuickPin), !choice && !_folded);
            KedUIUtil.SetActive(View.Rect(Refs.QuickStop), !choice && _folded && (_auto || _speedUp || _skipping));
            RefreshMarkers();
            ShowAdvanceHint();
        }

        private void RedrawTray()
        {
            if (_optionsBox == null) return;
            RefreshTray();
            if (_texts == null) return;
            string T(string key) => KedUIUtil.Text(_texts, key);
            void Mode(Refs key, Refs icon, bool selected)
            {
                Look(key)?.SetSelectedLook(selected);
                View.Image(icon).color = selected ? new Color32(39, 215, 234, 255) : new Color32(10, 91, 159, 255);
            }
            Mode(Refs.QuickPin, Refs.QuickPinIcon, _pinned);
            Mode(Refs.Quick_speed, Refs.Quick_speedIcon, _speedUp);
            Mode(Refs.Quick_skip, Refs.Quick_skipIcon, _skipping);
            Look(Refs.Quick_auto)?.SetSelectedLook(_auto);
            KedUIUtil.SetActive(View.Rect(Refs.Quick_autoIcon), !_auto);
            KedUIUtil.SetActive(View.Rect(Refs.QuickPause), _auto);

            string rate = _multiplier.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "×";
            KedUIUtil.SetText(View.Text(Refs.QuickLabel_pin), T(_pinned ? "play.unpin" : "play.pin"));
            KedUIUtil.SetText(View.Text(Refs.QuickLabel_speed), _speedUp ? rate : T("play.speed.off"));
            KedUIUtil.SetText(View.Text(Refs.QuickDetail_speed), _speedUp ?
                T("play.speed.active") : KedUIUtil.Format(_texts, "play.speed.rate", rate));
            KedUIUtil.SetText(View.Text(Refs.QuickDetail_skip), T(_onlyRead ? "play.skip.read" : "play.skip.all"));
            Color blue = new Color32(10, 91, 159, 255);
            View.Text(Refs.QuickDetail_speed).color = _speedUp ? Color.white : blue;
            View.Text(Refs.QuickDetail_skip).color = _skipping ? Color.white : blue;

            string status = _skipping ? T("PlayScreen.QuickLabel_skip") : _auto ? T("PlayScreen.QuickLabel_auto") : "";
            if (_speedUp) status = (status + "  " + rate).Trim();
            KedUIUtil.SetText(View.Text(Refs.QuickLabel_stop), status);
        }

        private void BindQuick(Refs key, Action action)
        {
            KedUIUtil.OnClick(View.Button(key), () =>
            {
                // 메뉴를 누르는 순간 선택지에서 포커스가 빠진다. UIPF가 패널을 열기 전에 원래 항목을 돌려놓는다.
                if (key == Refs.Quick_menu && _optionsBox.IsShowing)
                    RestoreFocus();
                else
                    KedUIUtil.ClearFocus();
                action();
            });
        }

        private KedButton Look(Refs key)
        {
            Button button = View.Button(key);
            return button != null && button.TryGetComponent(out KedButton look) ? look : null;
        }

        private void RegisterOptionTexts()
        {
            RectTransform container = View.Rect(Refs.OptionsContainer);
            if (container == null)
                return;

            Styled.Prune();

            foreach (TMP_Text text in container.GetComponentsInChildren<TMP_Text>(true))
                Styled.AddText(text, UITextRole.Body, UITextSizePolicy.Prefab);
        }
    }
}
