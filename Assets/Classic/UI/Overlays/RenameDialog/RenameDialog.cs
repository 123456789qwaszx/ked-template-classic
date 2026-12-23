using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class RenameDialog : ClassicDialog
    {
        private const int MaxCharacters = 32;

        [SerializeField] private TMP_InputField input;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private TMP_Text count;
        [SerializeField] private TMP_Text error;
        [SerializeField] private Button back;
        [SerializeField] private Button accept;

        private int _compositionFrame = -2;
        private bool _restoreFocus;

        // 한글을 확정하거나 조합을 취소한 키가 같은 프레임에 대화상자까지 닫지 않게 한다.
        internal bool EditingComposition =>
            !string.IsNullOrEmpty(Input.compositionString) || Time.frameCount <= _compositionFrame + 1;

        private void LateUpdate()
        {
            if (!string.IsNullOrEmpty(Input.compositionString))
                _compositionFrame = Time.frameCount;
            if (!_restoreFocus || EditingComposition) return;
            _restoreFocus = false;
            input.Select();
            input.ActivateInputField();
        }

        private void ValidateName(string value)
        {
            // TMP의 characterLimit은 UTF-16 단위이므로 입력 도중 자르지 않고 표시 글자 수를 센다.
            int length = StringInfo.ParseCombiningCharacters(value.Trim()).Length;
            bool valid = length <= MaxCharacters && !value.Contains('\n') && !value.Contains('\r');
            count.text = $"{length} / {MaxCharacters}";
            error.gameObject.SetActive(!valid);
            KedUIUtil.SetButton(accept, true, valid);
        }

        internal void Present(string initial, Action cancel, Action<string> rename)
        {
            _compositionFrame = -2;
            _restoreFocus = false;
            hint.text = T("32자까지 입력할 수 있습니다. 비우면 기본 이름으로 돌아갑니다.",
                "Up to 32 characters. Clear the field to restore the default name.");
            error.text = T("한 줄에 32자까지 입력할 수 있습니다.", "Use one line of up to 32 characters.");
            input.SetTextWithoutNotify(initial ?? string.Empty);
            ValidateName(input.text);

            bool finished = false;
            void Apply()
            {
                if (finished || !isActiveAndEnabled) return;
                if (EditingComposition || !accept.interactable)
                {
                    _restoreFocus = true;
                    return;
                }
                finished = true;
                rename(input.text.Trim());
            }

            void Submit(string _)
            {
                if (!input.wasCanceled) Apply();
                else if (EditingComposition) _restoreFocus = true;
            }

            Bind(back, T("취소", "Cancel"), () => cancel());
            Bind(accept, T("확인", "OK"), Apply);
            input.onValueChanged.AddListener(ValidateName);
            input.onSubmit.AddListener(Submit);
            OnClose(() =>
            {
                input.onValueChanged.RemoveListener(ValidateName);
                input.onSubmit.RemoveListener(Submit);
            });
            input.Select();
            input.ActivateInputField();
        }
    }
}
