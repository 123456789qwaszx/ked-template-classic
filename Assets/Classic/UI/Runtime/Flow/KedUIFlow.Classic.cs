using System;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // Classic에서만 쓰는 보조 조작부. 기존 UIPF의 화면과 각 페이지가 수명을 소유한다.
    public sealed partial class KedUIFlow
    {
        private static readonly Color Ink = new Color32(21, 47, 66, 255);
        private static readonly Color Teal = new Color32(15, 107, 112, 255);
        private static readonly Color Paper = new Color32(251, 249, 241, 255);
        internal RectTransform Overlay;
        internal bool English;
        private string T(string ko, string en) => English ? en : ko;
        private TMP_FontAsset _font;
        private GameObject _dialog;
        private GameObject _previousFocus;
        private CanvasGroup _underDialog;
        private bool _wasInteractable;
        private Action _cancelDialog;
        private int _lastInputFrame = -10;
        private TMP_Text _warning;
        private TaskCompletionSource<bool> _retry;
        private bool Blocked => _dialog != null || Time.frameCount <= _lastInputFrame + 1;

        private static RectTransform Box(Transform parent, string name, Rect rect)
        {
            var node = new GameObject(name, typeof(RectTransform));
            var t = (RectTransform)node.transform;
            t.SetParent(parent, false);
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0, 1);
            t.anchoredPosition = new Vector2(rect.x, -rect.y);
            t.sizeDelta = rect.size;
            return t;
        }

        private static void Stretch(RectTransform t)
        {
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = t.offsetMax = Vector2.zero;
        }

        private static void Clear(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old == null) return;
            old.gameObject.SetActive(false);
            old.SetParent(null, false);
            UnityEngine.Object.Destroy(old.gameObject);
        }

        private TMP_Text Label(Transform parent, Rect rect, string value, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = Box(parent, "Caption", rect).gameObject.AddComponent<TextMeshProUGUI>();
            if (_font == null) _font = _playScreen.GetComponentInChildren<TMP_Text>(true)?.font;
            if (_font != null) label.font = _font;
            label.richText = false;
            label.raycastTarget = false;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Min(15, size);
            label.fontSizeMax = size;
            label.color = color;
            label.alignment = alignment;
            label.text = value;
            return label;
        }

        private static void SetLabel(Component owner, string name, string value)
        {
            TMP_Text label = KedUIUtil.FindChild<TMP_Text>(owner, name);
            if (label == null) return;
            label.richText = false;
            label.text = value;
        }

        private Button ActionButton(Transform parent, Rect rect, string value, Action onClick)
        {
            var t = Box(parent, "Action", rect);
            Image image = t.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var button = t.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Ink;
            colors.highlightedColor = colors.selectedColor = Teal;
            colors.pressedColor = new Color32(7, 71, 78, 255);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
            Label(t, new Rect(8, 0, rect.width - 16, rect.height), value, 19, Color.white, TextAlignmentOptions.Center);
            return button;
        }

        private RectTransform Dialog(string title, int width, int height, Action cancel)
        {
            if (_dialog != null) CloseDialog();
            _previousFocus = EventSystem.current?.currentSelectedGameObject;
            var below = _ui.TopPanel ?? _ui.CurrentRoot;
            if (below != null && below.TryGetComponent(out _underDialog))
            {
                _wasInteractable = _underDialog.interactable;
                _underDialog.interactable = false;
            }
            var shade = Box(Overlay, "ClassicDialog", default);
            Stretch(shade);
            shade.gameObject.AddComponent<Image>().color = new Color32(9, 28, 45, 188);
            _dialog = shade.gameObject;
            _cancelDialog = cancel;
            var card = Box(shade, "Card", new Rect(0, 0, width, height));
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            card.anchoredPosition = Vector2.zero;
            card.gameObject.AddComponent<Image>().color = Paper;
            Label(card, new Rect(32, 20, width - 64, 50), title, 28, Ink);
            return card;
        }

        private void CloseDialog()
        {
            _lastInputFrame = Time.frameCount;
            _cancelDialog = null;
            if (_dialog == null) return;
            _dialog.SetActive(false);
            UnityEngine.Object.Destroy(_dialog);
            _dialog = null;
            if (_underDialog != null) _underDialog.interactable = _wasInteractable;
            _underDialog = null;
            var previous = _previousFocus;
            _previousFocus = null;
            if (previous != null && previous.activeInHierarchy &&
                previous.TryGetComponent<Selectable>(out var control) && control.isActiveAndEnabled && control.IsInteractable())
                EventSystem.current?.SetSelectedGameObject(previous);
        }

        private void Ask(string title, string body, string accept, Action action, Action cancel = null)
        {
            void Back() { CloseDialog(); cancel?.Invoke(); }
            var card = Dialog(title, 720, 302, Back);
            Label(card, new Rect(32, 78, 656, 112), body, 21, Ink);
            var back = ActionButton(card, new Rect(32, 216, 306, 54), T("취소", "Cancel"), Back);
            var ok = ActionButton(card, new Rect(360, 216, 328, 54), accept, () => { CloseDialog(); action(); });
            Link(back, ok);
            back.Select();
        }

        private static void Link(Button a, Button b)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = b, selectOnRight = b };
            a.navigation = nav;
            nav.selectOnLeft = nav.selectOnRight = a;
            b.navigation = nav;
        }

        public async Task WaitForSaveRetry(CancellationToken token)
        {
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _retry = pending;
            void Retry() { CloseDialog(); pending.TrySetResult(true); }
            var card = Dialog(T("저장을 기다리고 있어요", "Save paused"), 720, 302, null);
            Label(card, new Rect(32, 78, 656, 112),
                T("저장 공간과 폴더 권한을 확인한 뒤 다시 시도해 주세요. 마지막으로 저장한 기록은 그대로 있습니다.",
                  "Check disk space and folder permissions, then retry. Your last save is safe."), 21, Ink);
            var retry = ActionButton(card, new Rect(360, 216, 328, 54), T("다시 시도", "Retry"), Retry);
            var back = ActionButton(card, new Rect(32, 216, 306, 54), T("타이틀로", "Return to title"), () =>
            {
                CloseDialog();
                ReturnToTitle();
            });
            Link(back, retry);
            retry.Select();
            using (token.Register(() => pending.TrySetCanceled()))
            {
                try { await pending.Task; }
                finally
                {
                    if (_retry == pending) { _retry = null; if (card != null && _dialog != null && _dialog == card.parent.gameObject) CloseDialog(); }
                }
            }
        }

        public void AutoSaveStatus(bool failed)
        {
            if (_warning == null && failed)
            {
                _warning = Label(Overlay, new Rect(0, 0, 690, 44),
                    T("자동 저장 실패 · 다음 대사에서 재시도합니다", "Autosave failed · retrying on the next line"), 19,
                    Color.white, TextAlignmentOptions.Center);
                var t = _warning.rectTransform;
                t.anchorMin = t.anchorMax = t.pivot = new Vector2(.5f, 1);
                var outline = t.gameObject.AddComponent<Outline>();
                outline.effectColor = Ink;
            }
            if (_warning != null) _warning.gameObject.SetActive(failed);
        }

        internal void TickClassic()
        {
            PollDialogue();
            WatchDisplay();
            if (_dialog != null)
            {
                if (!Application.isFocused) return;
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) _cancelDialog?.Invoke();
                return;
            }
            if (Blocked || !_configured || _exiting || !Application.isFocused) return;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                _lastInputFrame = Time.frameCount;
                HandleCancel();
                return;
            }
            if (!IsPlayRoot || _ui.HasPanel || _launcher.IsTransitioning) return;
            if (_playScreen.Options.IsShowing)
            {
                if (Skipping) Features.EndRapidSkip();
                return;
            }
            if (_playScreen.IsHudHidden)
            {
                if (Input.GetKeyDown(KeyCode.Space)) { _controls.RestoreHud(); _lastInputFrame = Time.frameCount; }
                return;
            }
            if (Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.PageDown))
            {
                var scroll = _playScreen.GetComponentInChildren<PlayLineScroll>();
                if (scroll != null && scroll.IsOverflowing && scroll.TryGetComponent(out ScrollRect view) &&
                    view.viewport != null && view.content != null)
                {
                    float step = view.viewport.rect.height / Mathf.Max(1, view.content.rect.height - view.viewport.rect.height);
                    view.verticalNormalizedPosition = Mathf.Clamp01(view.verticalNormalizedPosition +
                        (Input.GetKeyDown(KeyCode.PageUp) ? 1 : -1) * step * .8f);
                }
            }
            else if (Input.GetKeyDown(KeyCode.L)) OpenBacklog();
            else if (Input.GetKeyDown(KeyCode.H)) _playScreen.SetHudHidden(true);
            else if (Input.GetKeyDown(KeyCode.F5) && _saves?.CanSave == true) OpenSave();
            else if (Input.GetKeyDown(KeyCode.F9) && _saves != null) OpenLoad();
        }
    }
}
