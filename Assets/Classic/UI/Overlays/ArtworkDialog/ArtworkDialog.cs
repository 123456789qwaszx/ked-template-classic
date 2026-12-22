using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class ArtworkDialog : ClassicDialog
    {
        [SerializeField] private Image art;
        [SerializeField] private Button close;

        internal void Present(Sprite sprite, Action dismiss)
        {
            art.sprite = sprite;
            OnClose(() => art.sprite = null);
            BindClose(close, dismiss);
        }
    }
}
