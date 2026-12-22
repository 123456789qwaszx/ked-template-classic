using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class ConfirmDialog : ClassicDialog
    {
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button back;
        [SerializeField] private Button accept;

        internal void Present(string message, string caption, Action cancel, Action confirm)
        {
            body.text = message;
            Bind(back, T("취소", "Cancel"), () => cancel());
            Bind(accept, caption, () => confirm());
            back.Select();
        }
    }
}
