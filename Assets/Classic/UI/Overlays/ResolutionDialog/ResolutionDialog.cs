using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Ked.Samples.UI
{
    public sealed class ResolutionDialog : ClassicDialog
    {
        [SerializeField] private Button[] sizes;
        [SerializeField] private Button native;
        [SerializeField] private Button close;

        internal override bool HasItems => sizes is { Length: > 0 };

        internal void Present(IReadOnlyList<Vector2Int> available, Action<Vector2Int> select, Action fullscreen, Action dismiss)
        {
            for (int i = 0; i < sizes.Length; ++i)
            {
                sizes[i].gameObject.SetActive(i < available.Count);
                if (i >= available.Count) continue;
                var size = available[i];
                Bind(sizes[i], $"{size.x} × {size.y}", () => select(size));
            }
            Bind(native, T("전체 화면 · 모니터 기본값", "Fullscreen · native"), () => fullscreen());
            BindClose(close, dismiss);
        }
    }
}
