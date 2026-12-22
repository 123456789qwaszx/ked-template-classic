using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class SaveManagerDialog : ClassicDialog
    {
        [Serializable]
        private sealed class Row
        {
            public GameObject root;
            public TMP_Text summary;
            public TMP_Text damaged;
            public Button rename;
            public Button copy;
            public Button delete;
        }

        [SerializeField] private TMP_Text empty;
        [SerializeField] private Row[] rows;
        [SerializeField] private Button prev;
        [SerializeField] private Button next;
        [SerializeField] private Button close;

        internal override bool HasItems => rows is { Length: > 0 };
        internal int PageSize => rows.Length;

        internal void Present(int offset, int count, Action<int> turn, Action dismiss)
        {
            empty.gameObject.SetActive(count == 0);
            empty.text = T("저장한 장면이 없습니다.", "No saved scenes.");
            foreach (var row in rows) row.root.SetActive(false);
            BindPages(prev, next, offset, PageSize, count, turn);
            BindClose(close, dismiss);
        }

        internal void SetRow(int index, int number, string summary, bool valid, Action rename, Action copy, Action delete)
        {
            var row = rows[index];
            row.root.SetActive(true);
            row.summary.text = $"{number:00}    {summary}";
            row.damaged.gameObject.SetActive(!valid);
            row.rename.gameObject.SetActive(valid);
            row.copy.gameObject.SetActive(valid);
            row.delete.gameObject.SetActive(valid);
            if (!valid)
            {
                row.damaged.text = T("손상 또는 버전 불일치 · 원본 보존", "Damaged or incompatible · retained");
                return;
            }
            Bind(row.rename, T("이름 변경", "Rename"), () => rename());
            Bind(row.copy, T("복제", "Duplicate"), () => copy());
            Bind(row.delete, T("삭제", "Delete"), () => delete());
        }
    }
}
