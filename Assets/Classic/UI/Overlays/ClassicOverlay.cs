using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // Classic의 보조창은 패널 스택과 별개로 표시된다.
    public abstract class ClassicOverlay : MonoBehaviour
    {
        internal bool English { get; set; }
        protected string T(string ko, string en) => English ? en : ko;
        internal virtual bool HasItems => true;

        internal void Prepare(bool english)
        {
            English = english;
            gameObject.SetActive(false);
            ((RectTransform)transform).anchoredPosition = Vector2.zero;
        }
    }

    public abstract class ClassicDialog : ClassicOverlay
    {
        [SerializeField] private TMP_Text title;
        private Action _release;

        internal void Open(string heading)
        {
            title.text = heading;
            gameObject.SetActive(true);
        }

        internal void Hide()
        {
            _release?.Invoke();
            _release = null;
            gameObject.SetActive(false);
        }

        protected void OnClose(Action cleanup) => _release += cleanup;

        protected void Bind(Button button, string label, UnityAction click)
        {
            button.GetComponentInChildren<TMP_Text>(true).text = label;
            button.onClick.AddListener(click);
            OnClose(() => button.onClick.RemoveListener(click));
        }

        protected void BindClose(Button button, Action close)
        {
            Bind(button, T("닫기", "Close"), () => close());
            button.Select();
        }

        protected void BindPages(Button prev, Button next, int start, int size, int total, Action<int> turn)
        {
            prev.gameObject.SetActive(start > 0);
            next.gameObject.SetActive(start + size < total);
            if (start > 0) Bind(prev, T("이전", "Previous"), () => turn(start - size));
            if (start + size < total) Bind(next, T("다음", "Next"), () => turn(start + size));
        }
    }
}
