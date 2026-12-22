using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class VoiceDialog : ClassicDialog
    {
        [Serializable]
        private sealed class Row
        {
            public GameObject root;
            public TMP_Text speaker;
            public TMP_Text volume;
            public Button minus;
            public Button plus;
            public Button toggle;
            public Button listen;
        }

        [SerializeField] private Row[] rows;
        [SerializeField] private Button prev;
        [SerializeField] private Button next;
        [SerializeField] private Button close;

        internal override bool HasItems => rows is { Length: > 0 };
        internal int PageSize => rows.Length;

        internal void Present(int offset, int count, Action<int> turn, Action dismiss, Action stopPreview)
        {
            foreach (var line in rows) line.root.SetActive(false);
            OnClose(stopPreview);
            BindPages(prev, next, offset, PageSize, count, turn);
            BindClose(close, dismiss);
        }

        internal void SetRow(int index, string speaker, Action<float> step, Action toggle, Action listen)
        {
            var row = rows[index];
            row.root.SetActive(true);
            row.speaker.text = speaker;
            Bind(row.minus, "−", () => step(-.1f));
            Bind(row.plus, "+", () => step(.1f));
            Bind(row.toggle, "", () => toggle());
            Bind(row.listen, T("미리 듣기", "Listen"), () => listen());
        }

        internal void SetVolume(int index, float volume, bool enabledVoice)
        {
            var row = rows[index];
            row.volume.text = Mathf.RoundToInt(volume * 100) + "%";
            row.toggle.GetComponentInChildren<TMP_Text>(true).text =
                enabledVoice ? T("소리 켜짐", "On") : T("음소거", "Muted");
        }
    }
}
