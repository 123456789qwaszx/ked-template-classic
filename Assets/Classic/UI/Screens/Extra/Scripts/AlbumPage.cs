using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [UIViewKey("Ked.AlbumPage")]
    public sealed class AlbumPage : UIPage<AlbumPage.Refs>
    {
        public enum Refs
        {
            Count, All, Favorites, PreviousPage, PageNumber, NextPage, Empty,
            Pictures, Stories, Wide, Trio, Files, NoteList, NoteArt,
            NoteHead, NoteFile, NoteTitle, NoteTag, NoteBody, AfterBlock, AfterHeading, AfterText, ReadNote
        }

        public event Action<int> Turn;
        public event Action<bool> Filter;
        public event Action<ArchiveEntry> Open, Like, ReadNote;
        public Func<string, Sprite> ResolvePicture;
        private GalleryView[] _cards = Array.Empty<GalleryView>();
        private ArchiveEntry _note;
        private bool _english;

        // 각 형태는 별도 프리팹 하위 그룹이다. 카드 수에 맞는 그룹만 보여 준다.
        public static Refs Layout(ArchiveKind kind, int visible) => kind == ArchiveKind.Notes ? Refs.Files :
            visible <= 2 ? Refs.Wide : visible == 3 ? Refs.Trio :
            kind == ArchiveKind.Album ? Refs.Pictures : Refs.Stories;

        private static readonly Refs[] Groups = { Refs.Pictures, Refs.Stories, Refs.Wide, Refs.Trio, Refs.Files };

        protected override void OnInitialize()
        {
            KedUIUtil.OnClick(View.Button(Refs.All), () => Filter?.Invoke(false));
            KedUIUtil.OnClick(View.Button(Refs.Favorites), () => Filter?.Invoke(true));
            KedUIUtil.OnClick(View.Button(Refs.PreviousPage), () => Turn?.Invoke(-1));
            KedUIUtil.OnClick(View.Button(Refs.NextPage), () => Turn?.Invoke(1));
            KedUIUtil.OnClick(View.Button(Refs.ReadNote), () => { if (_note != null) Open?.Invoke(_note); });
        }

        public bool HasCards()
        {
            foreach (var pair in new[] { ("Pictures", 6), ("Stories", 4), ("Wide", 2), ("Trio", 3), ("Files", 3) })
            {
                var group = KedUIUtil.FindChild<Transform>(this, pair.Item1);
                var cards = group?.GetComponentsInChildren<GalleryView>(true);
                if (cards == null || cards.Length != pair.Item2 || cards.Any(c => !c.Wired)) return false;
            }
            return true;
        }

        public static void Art(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.enabled = sprite != null;
            if (sprite != null && image.TryGetComponent<AspectRatioFitter>(out var fit))
                fit.aspectRatio = sprite.rect.width / Mathf.Max(1, sprite.rect.height);
        }

        public void Clear()
        {
            foreach (var card in _cards) card.Clear();
            _cards = Array.Empty<GalleryView>();
            _note = null;
            Art(View.Image(Refs.NoteArt), null);
        }

        public void Present(ArchiveKind kind, IReadOnlyList<ArchiveEntry> slice, int offset, int page, int pages,
            string count, bool favorites, bool english, Func<string, bool> visited, Func<string, bool> liked, string focus)
        {
            Clear();
            _english = english;
            var layout = Layout(kind, slice.Count);
            foreach (var group in Groups) View.Rect(group).gameObject.SetActive(group == layout && slice.Count > 0);
            View.Text(Refs.Count).text = count;
            View.Text(Refs.PageNumber).text = $"{page + 1:00}   /   {pages:00}";
            View.Text(Refs.Empty).text = favorites
                ? (english ? "No favorites here yet. Select the heart on a card." : "즐겨찾기가 비어 있습니다. 카드의 하트를 눌러 추가하세요.")
                : (english ? "No items available." : "감상할 항목이 없습니다.");
            KedUIUtil.SetActive(View.Text(Refs.Empty), slice.Count == 0);
            KedUIUtil.SetButton(View.Button(Refs.PreviousPage), pages > 1, page > 0);
            KedUIUtil.SetButton(View.Button(Refs.NextPage), pages > 1, page + 1 < pages);
            bool filters = kind == ArchiveKind.Scenes || kind == ArchiveKind.Album;
            void Toggle(Refs key, bool on, string label)
            {
                var look = View.Button(key).GetComponent<KedButton>();
                look.SetLabel(label);
                look.SetSelectedLook(on);
                look.SetVisible(filters);
            }
            Toggle(Refs.All, !favorites, english ? "All" : "전체");
            Toggle(Refs.Favorites, favorites, english ? "Favorites" : "즐겨찾기");
            View.Text(Refs.NoteHead).text = english ? "Library" : "자료 목록";
            View.Text(Refs.AfterHeading).text = english ? "After the ending" : "완독 후의 기록";
            View.Button(Refs.ReadNote).GetComponent<KedButton>().SetLabel(english ? "Read" : "펼쳐 읽기");
            _cards = View.Rect(layout).GetComponentsInChildren<GalleryView>(true);
            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                card.gameObject.SetActive(i < slice.Count);
                if (i >= slice.Count) continue;
                var item = slice[i];
                var art = item.Unlocked && kind != ArchiveKind.Notes ? ResolvePicture(item.Picture) : null;
                card.Render(item, offset + i + 1, english, !visited(item.Id), liked(item.Id), art,
                    itemToOpen => Open?.Invoke(itemToOpen), filters ? picked => Like?.Invoke(picked) : null, SelectCard);
            }
            var first = _cards.FirstOrDefault(c => c.Entry?.Unlocked == true && c.Entry.Id == focus)
                ?? _cards.FirstOrDefault(c => c.Entry?.Unlocked == true);
            if (layout == Refs.Files) SelectCard(first);
            if (first != null) KedUIUtil.Focus(first.Button);
            else if (filters) KedUIUtil.Focus(View.Button(Refs.All));
            else if (pages > 1) KedUIUtil.Focus(View.Button(page > 0 ? Refs.PreviousPage : Refs.NextPage));
            else KedUIUtil.ClearFocus();
        }

        private void SelectCard(GalleryView card)
        {
            if (card != null && card.Entry?.Kind != ArchiveKind.Notes) return;
            var entry = card?.Entry;
            if (entry != null && _note == entry) return;
            _note = entry;
            bool show = entry?.Unlocked == true;
            foreach (var row in _cards) row.HighlightNote(row == card);
            // EnvelopParent로 잘릴 때에도 작품에 지정한 인물·사물 쪽을 남긴다.
            var portrait = View.Image(Refs.NoteArt);
            portrait.rectTransform.pivot = new Vector2(show ? Mathf.Clamp01(entry.FocusX) : .5f, .5f);
            Art(portrait, show ? ResolvePicture(entry.Picture) : null);
            View.Text(Refs.NoteTitle).text = show ? entry.Title : _english ? "Locked" : "아직 열리지 않았습니다";
            View.Text(Refs.NoteTag).text = show ? entry.Subtitle : "";
            View.Text(Refs.NoteFile).text = show ? "FILE   " + card.Number : "FILE";
            View.Text(Refs.NoteBody).text = show ? entry.Pages.FirstOrDefault() :
                _english ? "Read further to unlock these notes." : "본편에서 관련 장면을 읽으면 자료가 열립니다.";
            View.Rect(Refs.AfterBlock).gameObject.SetActive(show && entry.Pages.Length > 1);
            View.Text(Refs.AfterText).text = show ? entry.Pages.ElementAtOrDefault(1) : "";
            View.Button(Refs.ReadNote).gameObject.SetActive(show);
            if (show)
            {
                card.SetViewed();
                ReadNote?.Invoke(entry);
            }
        }

        public void FavoriteFocused()
        {
            var current = KedUIUtil.CurrentFocus();
            var card = current != null ? current.GetComponentInParent<GalleryView>() : null;
            if (card?.Entry?.Unlocked == true && _cards.Contains(card)) Like?.Invoke(card.Entry);
        }
    }
}
