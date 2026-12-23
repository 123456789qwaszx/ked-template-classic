using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 한 장의 카드. 색상·마스크·그림의 기준점은 레이아웃별 프리팹에 남긴다.
    [RequireComponent(typeof(Button))]
    public sealed class GalleryView : MonoBehaviour, ISelectHandler, IPointerMoveHandler
    {
        [SerializeField] private Button open;
        [SerializeField] private TMP_Text title, number, detail;
        [SerializeField] private GameObject fresh, locked;
        [SerializeField] private Image picture;
        [SerializeField] private Button favorite;
        [SerializeField] private Image heart;
        [SerializeField] private TMP_Text replay;

        private Action<GalleryView> _select;
        public ArchiveEntry Entry { get; private set; }
        public Button Button => open;
        public string Number => number.text;
        public bool Wired => open && title && number && detail && fresh && locked &&
            (transform.parent.name == "NoteList" || (picture && favorite && heart));

        public void Render(ArchiveEntry entry, int index, bool english, bool isNew, bool liked,
            Sprite sprite, Action<ArchiveEntry> show, Action<ArchiveEntry> like, Action<GalleryView> select)
        {
            Entry = entry;
            _select = select;
            bool visible = entry.Unlocked;
            title.text = visible ? entry.Title : english ? "Locked" : "아직 열리지 않았습니다";
            detail.text = visible ? entry.Subtitle : "";
            number.text = index.ToString("00");
            locked.SetActive(!visible);
            fresh.SetActive(isNew && visible);
            open.interactable = visible;
            open.onClick.RemoveAllListeners();
            if (visible) open.onClick.AddListener(() => show(entry));
            if (replay != null)
                replay.text = visible ? (english ? "Read again" : "다시 읽기") : "";
            if (picture != null)
            {
                picture.rectTransform.pivot = new Vector2(entry.FocusX, entry.FocusY);
                picture.rectTransform.localScale = new Vector3(entry.Zoom, entry.Zoom, 1f);
                AlbumPage.Art(picture, visible ? sprite : null);
            }
            if (favorite != null)
            {
                favorite.onClick.RemoveAllListeners();
                favorite.gameObject.SetActive(visible && like != null);
                if (visible && like != null) favorite.onClick.AddListener(() => like(entry));
                heart.color = liked ? new Color32(255, 111, 114, 255) : Color.white;
            }
        }

        public void OnSelect(BaseEventData data) => _select?.Invoke(this);
        public void OnPointerMove(PointerEventData data)
        {
            if (data.delta != Vector2.zero && open.IsInteractable() && data.selectedObject != gameObject)
                data.selectedObject = gameObject;
        }

        public void HighlightNote(bool selected)
        {
            GetComponent<KedButton>().SetSelectedLook(selected);
            number.color = detail.color = selected ? new Color32(155, 246, 255, 255) : new Color32(4, 100, 123, 255);
        }

        public void SetViewed() => fresh.SetActive(false);
        public void Clear()
        {
            _select = null;
            Entry = null;
            open.onClick.RemoveAllListeners();
            if (favorite != null) favorite.onClick.RemoveAllListeners();
            if (picture != null) picture.sprite = null;
        }
    }
}
