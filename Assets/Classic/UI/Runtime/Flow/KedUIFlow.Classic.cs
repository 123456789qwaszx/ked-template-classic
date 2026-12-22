using System;
using System.Collections.Generic;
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
        internal IReadOnlyDictionary<Type, ClassicOverlay> Overlays;
        internal bool English;
        private string T(string ko, string en) => English ? en : ko;
        private ClassicDialog _dialog;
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

        private TView Dialog<TView>(string title, Action cancel) where TView : ClassicDialog
        {
            if (_dialog != null)
            {
                if (_dialog is RetryDialog) _retry?.TrySetCanceled();
                if (_dialog == _displayConfirmation) CancelDisplayChange();
                CloseDialog();
            }
            var window = (TView)Overlays[typeof(TView)];
            _previousFocus = EventSystem.current?.currentSelectedGameObject;
            var below = _ui.TopPanel ?? _ui.CurrentRoot;
            if (below != null && below.TryGetComponent(out _underDialog))
            {
                _wasInteractable = _underDialog.interactable;
                _underDialog.interactable = false;
            }
            _dialog = window;
            _cancelDialog = cancel;
            window.Open(title);
            return window;
        }

        private void CloseDialog()
        {
            _lastInputFrame = Time.frameCount;
            _cancelDialog = null;
            if (_dialog == null) return;
            var previousDialog = _dialog;
            _dialog = null;
            previousDialog.Hide();
            if (_underDialog != null) _underDialog.interactable = _wasInteractable;
            _underDialog = null;
            var previous = _previousFocus;
            _previousFocus = null;
            if (!_disposed && previous != null && previous.activeInHierarchy &&
                previous.TryGetComponent<Selectable>(out var control) && control.isActiveAndEnabled && control.IsInteractable())
                EventSystem.current?.SetSelectedGameObject(previous);
        }

        private void Ask(string title, string body, string accept, Action action, Action cancel = null)
        {
            void Back() { CloseDialog(); cancel?.Invoke(); }
            Dialog<ConfirmDialog>(title, Back).Present(body, accept, Back, () =>
            {
                CloseDialog();
                action();
            });
        }

        public async Task WaitForSaveRetry(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            _retry?.TrySetCanceled();
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var view = Dialog<RetryDialog>(T("저장을 기다리고 있어요", "Save paused"), null);
            _retry = pending;
            view.Present(() =>
            {
                pending.TrySetResult(true);
                CloseDialog();
            }, () =>
            {
                CloseDialog();
                ReturnToTitle();
                pending.TrySetCanceled();
            });
            using (token.Register(() => pending.TrySetCanceled()))
            {
                try { await pending.Task; }
                finally
                {
                    if (_retry == pending)
                    {
                        _retry = null;
                        if (!_disposed && _dialog == view) CloseDialog();
                    }
                }
            }
        }

        public void AutoSaveStatus(bool failed)
        {
            if (_disposed) return;
            ((AutoSaveWarning)Overlays[typeof(AutoSaveWarning)]).Present(failed);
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
