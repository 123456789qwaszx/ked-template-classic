using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 화면은 그리기와 포커스만 소유한다. 슬롯 번호와 파일을 확인하는 일은 SaveSlotControls가 맡는다.
    public abstract class SaveSlotsPage : UIPage<SaveSlotsPage.Refs>, ILocalizedView
    {
        [SerializeField] private Button manageSlots;
        public Button ManageSlots => manageSlots;
        public const int SlotsPerPage = 12;
        public enum Refs
        {
            Manual, Pager, PageInfo, SlotGrid,
            Slot_1, Slot_2, Slot_3, Slot_4, Slot_5, Slot_6, Slot_7, Slot_8, Slot_9, Slot_10, Slot_11, Slot_12,
            SlotHint, PreviousPage, CurrentPage, NextPage, RetrySlots, Detail, DetailImage, DetailTitle, DetailMeta, DetailLine
        }

        public enum Hint { Ready, NoSaves, Unreadable }

        public sealed class Model
        {
            public Hint Hint;
            public int Page, PageCount, FocusCard = -1;
            public bool CanPrevious, CanNext;
            public SaveSlotCard.Model[] Cards;
        }

        public event Action PreviousClicked, NextClicked;
        public event Action<int> CardClicked, CardFocused;
        public Action<int> Manage;
        public Action Retry;
        public bool English;
        private readonly SaveSlotCard[] _cards = new SaveSlotCard[SlotsPerPage];
        private Model _model;
        private int _cell = -1;
        private Localizer _texts;
        protected abstract string ReadyHintKey { get; }
        private string T(string ko, string en) => English ? en : ko;

        protected override void OnInitialize()
        {
            KedUIUtil.OnClick(View.Button(Refs.PreviousPage), () => PreviousClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.NextPage), () => NextClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.RetrySlots), () => Retry?.Invoke());
            KedUIUtil.OnClick(manageSlots, () => Manage?.Invoke(-1));
            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i] = View.Widget<SaveSlotCard>((Refs)((int)Refs.Slot_1 + i));
                card.EnsureInitialized();
                card.Index = i;
                card.Clicked += index => { StopHover(); KedUIUtil.Focus(card.Selectable); CardClicked?.Invoke(index); };
                card.Managed += index => { StopHover(); KedUIUtil.Focus(KedUIUtil.FindChild<Button>(card, "More")); Manage?.Invoke(index); };
            }
        }

        public void Present(Model model)
        {
            bool changedPage = _model == null || model.Page != _model.Page || model.FocusCard >= 0;
            _model = model;
            if (changedPage) StopHover();
            Redraw();
            if (model.FocusCard >= 0 && model.Cards[model.FocusCard].Selectable)
                KedUIUtil.Focus(_cards[model.FocusCard].Selectable);
            else if (model.Hint == Hint.Unreadable)
                KedUIUtil.Focus(View.Button(Refs.RetrySlots));
            else if (model.Hint == Hint.NoSaves)
                KedUIUtil.Focus(KedUIUtil.FindChild<Button>(this, "Source0"));
            else if (_cell < 0 && model.Hint == Hint.Ready)
                KedUIUtil.Focus(View.Button(Refs.RetrySlots).isActiveAndEnabled ? View.Button(Refs.RetrySlots)
                    : View.Button(model.CanNext ? Refs.NextPage : Refs.PreviousPage));
        }

        public void Relocalize(Localizer localizer)
        {
            _texts = localizer;
            Redraw();
        }

        private void Redraw()
        {
            if (_model == null) return;
            bool ready = _model.Hint == Hint.Ready;
            bool readOnly = Array.TrueForAll(_model.Cards, card => card.ReadOnly);
            KedUIUtil.SetActive(View.Rect(Refs.SlotGrid), ready);
            KedUIUtil.SetActive(View.Rect(Refs.Pager), ready);
            int start = _model.Page * SlotsPerPage + 1;
            KedUIUtil.SetText(View.Text(Refs.PageInfo), readOnly ? T("최신순", "Newest") : $"{start:00}  –  {start + SlotsPerPage - 1:00}");
            KedUIUtil.SetText(View.Text(Refs.CurrentPage), $"{_model.Page + 1:00}   /   {_model.PageCount:00}");
            KedUIUtil.SetButton(View.Button(Refs.PreviousPage), true, _model.CanPrevious);
            KedUIUtil.SetButton(View.Button(Refs.NextPage), true, _model.CanNext);
            bool invalid = false;
            _cell = -1;
            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _model.Cards[i];
                if (card.Selected) _cell = i;
                invalid |= card.Filled && !card.Selectable;
                _cards[i].Present(card, English);
            }
            bool details = ready && _cell >= 0;
            KedUIUtil.SetActive(View.Rect(Refs.Detail), details);
            KedUIUtil.SetActive(View.Rect(Refs.SlotHint), !ready);
            string hint = _model.Hint == Hint.NoSaves ? "slots.hint.none" :
                _model.Hint == Hint.Unreadable ? "slots.hint.unreadable" : ReadyHintKey;
            KedUIUtil.SetText(View.Text(Refs.SlotHint), KedUIUtil.Text(_texts, hint));
            var retry = View.Button(Refs.RetrySlots);
            retry.GetComponent<KedButton>().SetLabel(readOnly ? T("번호 확인 불가 · 읽기 전용 · 재시도", "Read-only · Retry numbering")
                : T("기록을 읽지 못했습니다 · 다시 확인", "Check unreadable saves again"));
            KedUIUtil.SetButton(retry, readOnly || invalid || _model.Hint == Hint.Unreadable, true);
            var selected = details ? _model.Cards[_cell] : null;
            bool canManage = selected != null && selected.CanManage;
            KedUIUtil.SetButton(manageSlots, canManage, canManage);
            if (!details) return;

            var art = View.Image(Refs.DetailImage);
            art.sprite = selected.Image;
            KedUIUtil.SetActive(art, selected.Image != null);
            string name = selected.Filled ? selected.Title : T("새로 저장", "New save");
            if (selected.Locked) name += T("   ·   잠금", "   ·   Locked");
            KedUIUtil.SetText(View.Text(Refs.DetailTitle), selected.ReadOnly ? name : $"{selected.Number:00}    {name}");
            KedUIUtil.SetText(View.Text(Refs.DetailMeta), selected.Meta);
            KedUIUtil.SetText(View.Text(Refs.DetailLine), selected.Line);
        }

        public void StopHover()
        {
            foreach (var card in _cards) card?.CancelHover();
        }

        // 그리드 안의 방향키 이동은 빈칸을 건너뛴다. 포인터로 잠깐 가로지른 칸은 선택하지 않는다.
        public void ReadInput()
        {
            if (_model == null) return;
            bool prev = Input.GetKeyDown(KeyCode.PageUp);
            if (prev || Input.GetKeyDown(KeyCode.PageDown))
            {
                if (prev) PreviousClicked?.Invoke();
                else NextClicked?.Invoke();
                return;
            }
            if (Input.GetKeyDown(KeyCode.M) && manageSlots.isActiveAndEnabled)
            {
                StopHover();
                Manage?.Invoke(-1);
                return;
            }
            if (_model.Hint != Hint.Ready) return;
            var focus = KedUIUtil.CurrentFocus();
            int delta = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ? -1 :
                Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ? 1 :
                Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -4 :
                Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 4 : 0;
            if (delta != 0 && _cell >= 0 && (!focus || focus.transform.IsChildOf(View.Rect(Refs.SlotGrid))))
            {
                StopHover();
                for (int i = _cell + delta; i >= 0 && i < SlotsPerPage; i += delta)
                {
                    if (!_model.Cards[i].Selectable) continue;
                    Move(i);
                    break;
                }
                return;
            }
            foreach (var card in _cards)
            {
                if (!card.HoverReady) continue;
                card.CancelHover();
                if (card.Selectable.IsInteractable()) Move(card.Index);
                return;
            }
        }

        private void Move(int index)
        {
            CardFocused?.Invoke(index);
            KedUIUtil.Focus(_cards[index].Selectable);
        }

        public Button GridFocus => _cell >= 0 ? _cards[_cell].Selectable : null;
    }
}
