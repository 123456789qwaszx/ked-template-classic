using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class RetryDialog : ClassicDialog
    {
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button back;
        [SerializeField] private Button accept;

        internal void Present(Action retry, Action returnHome)
        {
            body.text = T("저장 공간과 폴더 권한을 확인한 뒤 다시 시도해 주세요. 마지막으로 저장한 기록은 그대로 있습니다.",
                "Check disk space and folder permissions, then retry. Your last save is safe.");
            Bind(back, T("타이틀로", "Return to title"), () => returnHome());
            Bind(accept, T("다시 시도", "Retry"), () => retry());
            accept.Select();
        }
    }
}
