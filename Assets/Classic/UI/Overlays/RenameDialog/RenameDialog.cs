using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class RenameDialog : ClassicDialog
    {
        [SerializeField] private TMP_InputField input;
        [SerializeField] private Button back;
        [SerializeField] private Button accept;

        internal void Present(string initial, Action cancel, Action<string> rename)
        {
            input.SetTextWithoutNotify(initial ?? string.Empty);
            bool finished = false;
            void Apply()
            {
                if (finished || !isActiveAndEnabled) return;
                finished = true;
                rename(input.text.Trim());
            }
            void Submit(string _) { if (!input.wasCanceled) Apply(); }
            Bind(back, T("취소", "Cancel"), () => cancel());
            Bind(accept, T("확인", "OK"), Apply);
            input.onSubmit.AddListener(Submit);
            OnClose(() => input.onSubmit.RemoveListener(Submit));
            input.Select();
            input.ActivateInputField();
        }
    }
}
