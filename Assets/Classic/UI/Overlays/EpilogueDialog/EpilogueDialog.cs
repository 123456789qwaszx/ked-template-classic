using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class EpilogueDialog : ClassicDialog
    {
        [SerializeField] private TMP_Text body;
        [SerializeField] private TMP_Text credit;
        [SerializeField] private Button close;

        internal void Present(string text, string workTitle, Action dismiss)
        {
            body.text = text;
            credit.text = workTitle + "\nKED Classic    ·    Noto Sans KR";
            BindClose(close, dismiss);
        }
    }
}
