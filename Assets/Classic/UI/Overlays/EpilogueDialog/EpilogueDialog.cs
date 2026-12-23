using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 완독한 장면과 부록은 읽기 전용으로 연다. 본편의 라인 실행기와 저장 지점은 사용하지 않는다.
    public sealed class EpilogueDialog : ClassicDialog, IPointerClickHandler
    {
        [SerializeField] private Image art;
        [SerializeField] private TMP_Text category, counter;
        [SerializeField] private GameObject nameplate;
        [SerializeField] private TMP_Text speaker, body, scrollHint;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private Button previous, next, close;

        private ArchiveEntry _item;
        private int _page;
        private Action _back;

        public void Present(ArchiveEntry item, bool english, Action back)
        {
            if (item?.Unlocked != true || item.Pages == null || item.Pages.Length == 0)
            {
                back();
                return;
            }
            English = english;
            _item = item;
            _back = back;
            art.sprite = ArtworkDialog.Picture(item.Picture);
            art.enabled = art.sprite != null;
            category.text = item.Kind switch
            {
                ArchiveKind.Scenes => T("장면 감상", "Scene"),
                ArchiveKind.Notes => T("자료", "Notes"),
                _ => T("후일담", "Afterword")
            };
            scrollHint.text = T("긴 글은 스크롤로 읽을 수 있습니다.", "Scroll to read the rest.");
            Bind(close, T("감상 종료", "Return"), () => back());
            Bind(previous, T("이전", "Previous"), Backward);
            Bind(next, T("다음", "Next"), Forward);
            OnClose(() =>
            {
                _item = null;
                _back = null;
                art.sprite = null;
                body.text = string.Empty;
                speaker.text = string.Empty;
            });
            ShowPage(0);
            KedUIUtil.Focus(next);
        }

        private void ShowPage(int page)
        {
            _page = page;
            var line = _item.Pages[page] ?? string.Empty;
            string who = _item.Speakers != null && page < _item.Speakers.Length ? _item.Speakers[page] : null;
            bool note = _item.Kind == ArchiveKind.Notes;
            if (note) who = page == 0 ? _item.Subtitle : T("완독 후", "After reading");
            bool named = !string.IsNullOrWhiteSpace(who);
            nameplate.SetActive(named);
            speaker.text = who ?? string.Empty;
            body.text = named && !note && line.StartsWith(who + ": ", StringComparison.Ordinal)
                ? line.Substring(who.Length + 2) : line;
            counter.text = $"{page + 1:00} / {_item.Pages.Length:00}";
            KedUIUtil.SetButton(previous, _item.Pages.Length > 1, page > 0);
            next.GetComponent<KedButton>().SetLabel(page + 1 == _item.Pages.Length
                ? T("마치기", "Finish") : T("다음", "Next"));

            scroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.verticalNormalizedPosition = 1f;
            scrollHint.gameObject.SetActive(Overflow > 1f);
        }

        private float Overflow => scroll.content.rect.height - scroll.viewport.rect.height;

        private bool ScrollByPage(int direction)
        {
            float range = Overflow;
            if (range <= 1f) return false;
            float position = scroll.verticalNormalizedPosition;
            if ((direction > 0 ? position : 1f - position) * range <= 1f) return false;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(position - direction * .8f * scroll.viewport.rect.height / range);
            return true;
        }

        private void Forward()
        {
            if (ScrollByPage(1)) return;
            if (_page + 1 < _item.Pages.Length) ShowPage(_page + 1);
            else _back();
        }

        private void Backward()
        {
            if (ScrollByPage(-1) || _page == 0) return;
            ShowPage(_page - 1);
            if (!previous.interactable) KedUIUtil.Focus(next);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_item == null || e.button != PointerEventData.InputButton.Left || e.dragging) return;
            KedUIUtil.Focus(next);
            Forward();
        }

        private void Update()
        {
            if (_item == null || !Application.isFocused) return;
            if (Input.GetKeyDown(KeyCode.PageUp)) Backward();
            else if (Input.GetKeyDown(KeyCode.PageDown)) Forward();
        }
    }
}
