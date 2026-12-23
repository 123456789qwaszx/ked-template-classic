using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [UIViewKey("Ked.SaveSlotCard")]
    public sealed class SaveSlotCard : UIBase<SaveSlotCard.Refs>, IPointerEnterHandler, IPointerExitHandler
    {
        public enum Refs
        {
            CardButton, CardThumbnail, CardNumber, CardNumberText, CardTitle, CardEmpty, CardBlank,
            CardFallback, CardLatest, RecentText, CardLocked, CardSelected, More
        }

        public sealed class Model
        {
            public bool Filled, IsNewSlot, Selectable, Selected, Latest, Locked, ReadOnly;
            public bool CanManage => Filled && Selectable && !ReadOnly;
            public int Number, PlaySeconds;
            public string Title, Chapter, Line;
            public DateTime SavedAtUtc;
            public Sprite Image;
            public string Meta;
        }

        public event Action<int> Clicked, Managed;
        public int Index { get; set; }
        public Button Selectable => View.Button(Refs.CardButton);
        private float _hoverAt = float.PositiveInfinity;

        protected override void OnInitialize()
        {
            KedUIUtil.OnClick(Selectable, () => Clicked?.Invoke(Index));
            KedUIUtil.OnClick(View.Button(Refs.More), () => Managed?.Invoke(Index));
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (Selectable.IsInteractable() && data.pointerId < 0)
                _hoverAt = Time.unscaledTime + 0.215f;
        }

        public void OnPointerExit(PointerEventData data) => CancelHover();
        public void CancelHover() => _hoverAt = float.PositiveInfinity;
        public bool HoverReady => Time.unscaledTime >= _hoverAt;

        public void Present(Model model, bool english)
        {
            bool valid = model.Filled && model.Selectable;
            KedUIUtil.SetActive(View.Rect(Refs.CardBlank), !model.Filled);
            KedUIUtil.SetActive(View.Rect(Refs.CardLatest), model.Latest);
            KedUIUtil.SetActive(View.Rect(Refs.CardLocked), model.Locked);
            KedUIUtil.SetActive(View.Rect(Refs.CardSelected), model.Selected);
            KedUIUtil.SetActive(View.Rect(Refs.CardNumber), !model.ReadOnly);
            KedUIUtil.SetText(View.Text(Refs.RecentText), english ? "Latest" : "최근");
            KedUIUtil.SetText(View.Text(Refs.CardNumberText), model.Number.ToString("00"));
            KedUIUtil.SetText(View.Text(Refs.CardTitle), valid ? model.Title :
                (english ? "Cannot load · Check again" : "불러오기 불가 · 다시 확인"));
            KedUIUtil.SetText(View.Text(Refs.CardEmpty), model.IsNewSlot
                ? (english ? "New save" : "새로 저장") : (english ? "Empty" : "빈 슬롯"));
            KedUIUtil.SetText(View.Text(Refs.CardFallback), english ? "No preview" : "그림 없음");
            Image art = View.Image(Refs.CardThumbnail);
            art.sprite = model.Image;
            KedUIUtil.SetActive(art, model.Image != null);
            KedUIUtil.SetActive(View.Rect(Refs.CardFallback), model.Image == null);
            if (model.Image != null)
                art.GetComponent<AspectRatioFitter>().aspectRatio = model.Image.rect.width / model.Image.rect.height;
            KedUIUtil.SetButton(View.Button(Refs.More), model.CanManage, model.CanManage);
            KedUIUtil.SetButton(Selectable, true, model.Selectable);
        }
    }
}
