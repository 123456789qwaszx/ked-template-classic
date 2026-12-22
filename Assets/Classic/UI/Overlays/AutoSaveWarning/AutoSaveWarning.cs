using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class AutoSaveWarning : ClassicOverlay
    {
        [SerializeField] private TMP_Text message;

        internal void Present(bool failed)
        {
            if (failed)
                message.text = T("자동 저장 실패 · 다음 대사에서 재시도합니다",
                    "Autosave failed · retrying on the next line");
            gameObject.SetActive(failed);
        }
    }
}
