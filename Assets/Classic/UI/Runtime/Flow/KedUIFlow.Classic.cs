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
        internal ClassicControls Controls;
        internal bool English;
        private string T(string ko, string en) => English ? en : ko;
        private GameObject _dialog;
        private GameObject _previousFocus;
        private CanvasGroup _underDialog;
        private bool _wasInteractable;
        private Action _cancelDialog;
        private int _lastInputFrame = -10;
        private TaskCompletionSource<bool> _retry;
        private bool Blocked => _dialog != null || Time.frameCount <= _lastInputFrame + 1;

        private static void SetLabel(Component owner, string name, string value)
        {
            TMP_Text label = KedUIUtil.FindChild<TMP_Text>(owner, name);
            if (label == null) return;
            label.richText = false;
            label.text = value;
        }

        private static Button Bind(Button button, string caption, Action click)
        {
            button.onClick.RemoveAllListeners();
            button.GetComponentInChildren<TMP_Text>(true).text = caption;
            button.onClick.AddListener(() => click());
            button.gameObject.SetActive(true);
            return button;
        }

        private void PageButtons(Button prev, Button next, int start, int size, int total, Action<int> turn)
        {
            prev.gameObject.SetActive(start > 0);
            next.gameObject.SetActive(start + size < total);
            if (start > 0) Bind(prev, T("이전", "Previous"), () => turn(start - size));
            if (start + size < total) Bind(next, T("다음", "Next"), () => turn(start + size));
        }

        private void Dialog(ClassicControls.Dialog window, string title, Action cancel)
        {
            if (_dialog != null) CloseDialog();
            _previousFocus = EventSystem.current?.currentSelectedGameObject;
            var below = _ui.TopPanel ?? _ui.CurrentRoot;
            if (below != null && below.TryGetComponent(out _underDialog))
            {
                _wasInteractable = _underDialog.interactable;
                _underDialog.interactable = false;
            }
            _dialog = window.root;
            _cancelDialog = cancel;
            window.title.text = title;
            _dialog.SetActive(true);
        }

        private void CloseDialog()
        {
            _lastInputFrame = Time.frameCount;
            _cancelDialog = null;
            if (_dialog == null) return;
            _dialog.SetActive(false);
            if (_dialog == Controls.rename.root) Controls.rename.input.onSubmit.RemoveAllListeners();
            if (_dialog == Controls.picture.root) Controls.picture.art.sprite = null;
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
            var view = Controls.question;
            Dialog(view, title, Back);
            view.body.text = body;
            var back = Bind(view.back, T("취소", "Cancel"), Back);
            Bind(view.accept, accept, () => { CloseDialog(); action(); });
            back.Select();
        }

        public async Task WaitForSaveRetry(CancellationToken token)
        {
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _retry = pending;
            void Retry() { CloseDialog(); pending.TrySetResult(true); }
            var view = Controls.retry;
            Dialog(view, T("저장을 기다리고 있어요", "Save paused"), null);
            view.body.text =
                T("저장 공간과 폴더 권한을 확인한 뒤 다시 시도해 주세요. 마지막으로 저장한 기록은 그대로 있습니다.",
                  "Check disk space and folder permissions, then retry. Your last save is safe.");
            var retry = Bind(view.accept, T("다시 시도", "Retry"), Retry);
            Bind(view.back, T("타이틀로", "Return to title"), () =>
            {
                CloseDialog();
                ReturnToTitle();
            });
            retry.Select();
            using (token.Register(() => pending.TrySetCanceled()))
            {
                try { await pending.Task; }
                finally
                {
                    if (_retry == pending)
                    {
                        _retry = null;
                        if (!_disposed && _dialog == view.root) CloseDialog();
                    }
                }
            }
        }

        public void AutoSaveStatus(bool failed)
        {
            if (_disposed) return;
            if (failed)
                Controls.warning.message.text = T("자동 저장 실패 · 다음 대사에서 재시도합니다",
                    "Autosave failed · retrying on the next line");
            Controls.warning.root.SetActive(failed);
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
