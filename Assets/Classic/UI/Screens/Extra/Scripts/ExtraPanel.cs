using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 표지 메뉴와 상단 탭은 한 순서로 묶고, 작품에 없는 종류는 양쪽 모두에서 뺀다.
    [UIViewKey("Ked.ExtraPanel")]
    public sealed class ExtraPanel : UIPanel<ExtraPanel.Refs>, IUIPageOwner
    {
        public enum Refs
        {
            SafeAreaRoot, Background, Frame, Cover, Hub, Logo, WorkPlate, WorkFallback, HubHeading,
            HubAlbum, HubScenes, HubMusic, HubEpilogue, HubNotes, HubBack,
            Chrome, SectionTitle, SectionEnglish, Back, WorkTitle, Hint, PageRoot,
            TabAlbum, TabScenes, TabMusic, TabEpilogue, TabNotes
        }

        public static readonly IReadOnlyList<ArchiveKind> Order = Array.AsReadOnly(new[]
        {
            ArchiveKind.Album, ArchiveKind.Scenes, ArchiveKind.Music, ArchiveKind.Epilogue, ArchiveKind.Notes
        });

        private static readonly string[] Names = { "앨범", "장면", "음악", "후일담", "자료" };
        private static readonly string[] EnglishNames = { "Gallery", "Scenes", "Music", "Epilogue", "Library" };
        private readonly KedButton[] _menu = new KedButton[Order.Count], _tabs = new KedButton[Order.Count];
        private readonly GameObject[] _menuMarks = new GameObject[Order.Count], _tabMarks = new GameObject[Order.Count];
        private bool _english;
        public event Action BackClicked;
        public event Action<ArchiveKind> TabClicked;
        public RectTransform PageRoot => View.Rect(Refs.PageRoot);

        protected override void OnInitialize()
        {
            foreach (var key in new[] { Refs.Back, Refs.HubBack })
                KedUIUtil.OnClick(View.Button(key), () => BackClicked?.Invoke());

            for (int i = 0; i < Order.Count; i++)
            {
                var kind = Order[i];
                _menu[i] = View.Button(Refs.HubAlbum + i).GetComponent<KedButton>();
                _tabs[i] = View.Button(Refs.TabAlbum + i).GetComponent<KedButton>();
                _menuMarks[i] = _menu[i].transform.Find("New").gameObject;
                _tabMarks[i] = _tabs[i].transform.Find("New").gameObject;
                KedUIUtil.OnClick(_menu[i].Button, () => TabClicked?.Invoke(kind));
                KedUIUtil.OnClick(_tabs[i].Button, () => TabClicked?.Invoke(kind));
            }
        }

        public void Present(Sprite cover, Sprite logo, string work, bool english, Predicate<ArchiveKind> available)
        {
            _english = english;
            void Art(Refs key, Sprite sprite)
            {
                View.Image(key).sprite = sprite;
                View.Image(key).enabled = sprite != null;
            }
            Art(Refs.Cover, cover);
            Art(Refs.Logo, logo);
            View.Rect(Refs.WorkPlate).gameObject.SetActive(logo == null);
            View.Text(Refs.WorkFallback).text = work;
            View.Text(Refs.WorkTitle).text = work;
            View.Text(Refs.HubHeading).text = english ? "EXTRAS" : "감상";
            View.Button(Refs.HubBack).GetComponent<KedButton>().SetLabel(english ? "Back" : "돌아가기");
            View.Button(Refs.Back).GetComponent<KedButton>().SetLabel(english ? "Back" : "뒤로");
            foreach (var row in GetComponentsInChildren<TitleMenuItem>(true)) row.ShowCaption(!english);
            for (int i = 0; i < Order.Count; i++)
            {
                bool show = available(Order[i]);
                string title = english ? EnglishNames[i] : Names[i];
                _menu[i].SetLabel(title);
                _tabs[i].SetLabel(title);
                _menu[i].SetVisible(show);
                _tabs[i].SetVisible(show);
            }
        }

        public void MarkNew(Predicate<ArchiveKind> hasNew)
        {
            for (int i = 0; i < Order.Count; i++)
            {
                bool mark = hasNew(Order[i]);
                _menuMarks[i].SetActive(mark);
                _tabMarks[i].SetActive(mark);
            }
        }

        public void Show(ArchiveKind kind, bool hub)
        {
            View.Rect(Refs.Hub).gameObject.SetActive(hub);
            View.Rect(Refs.Chrome).gameObject.SetActive(!hub);
            PageRoot.gameObject.SetActive(!hub);
            for (int i = 0; i < Order.Count; i++)
            {
                bool current = kind == Order[i];
                _tabs[i].SetSelectedLook(current);
                _tabs[i].transform.Find(_tabs[i].name + "Icon").GetComponent<Image>().color = current
                    ? new Color32(55, 234, 243, 255) : new Color32(7, 94, 159, 255);
                if (!current) continue;
                View.Text(Refs.SectionTitle).text = _english ? EnglishNames[i] : Names[i];
                View.Text(Refs.SectionEnglish).text = _english ? "" : EnglishNames[i].ToUpperInvariant();
                if (hub) KedUIUtil.Focus(_menu[i].Button);
            }
        }

        public void ShowHint(string text) => View.Text(Refs.Hint).text = text;

        public void RestoreFocus(ArchiveKind kind, bool hub)
        {
            for (int i = 0; i < Order.Count; i++)
                if (kind == Order[i]) KedUIUtil.Focus((hub ? _menu[i] : _tabs[i]).Button);
        }
    }
}
