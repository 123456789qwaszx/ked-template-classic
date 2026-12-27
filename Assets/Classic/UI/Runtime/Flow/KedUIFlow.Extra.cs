using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 타이틀에서 들어온 감상은 본편 재생기를 사용하지 않는다. 닫을 때는 UIPF가 이전 초점을 복원한다.
    public sealed partial class KedUIFlow
    {
        private readonly Dictionary<ArchiveKind, List<ArchiveEntry>> _archive = new();
        private readonly List<ArchiveKind> _sections = new();
        private ArchiveKind _section;
        private bool _hub, _favorites;
        private int _archivePage;
        private AlbumPage _grid;
        private bool _musicNew;

        private bool CanOpenArchive()
        {
            if (Library?.Scripts == null || _story?.Chapters.Count is not > 0) return false;
            return Album().Count > 0 || ClassicMusic.Available(Library) ||
                ArchiveEntries(ArchiveKind.Scenes).Count > 0 || ArchiveEntries(ArchiveKind.Notes).Count > 0 ||
                ArchiveEntries(ArchiveKind.Epilogue).Count > 0;
        }

        private void OpenExtra()
        {
            _musicNew = ClassicMusic.HasNew(Library);
            _archive.Clear();
            _sections.Clear();
            foreach (var kind in ExtraPanel.Order)
            {
                if (kind == ArchiveKind.Music)
                {
                    if (Library != null && ClassicMusic.Available(Library)) _sections.Add(kind);
                    continue;
                }
                var rows = ArchiveEntries(kind);
                if (rows.Count == 0) continue;
                _archive.Add(kind, rows);
                _sections.Add(kind);
            }
            if (_sections.Count == 0) { RefreshTitle(_ui.GetUI<TitleScreen>()); return; }
            PushPanel<ExtraPanel>(panel =>
            {
                BindView(panel, ApplyBindings);
                panel.Present(ClassicLibrary.BackgroundArt("cover"), TitleArt("title/logo.png"),
                    Library.Title, English, _sections.Contains);
                _hub = true;
                _section = _sections[0];
                RefreshMarks();
                if (_sections.Count == 1) SelectExtraTab(_section);
                else ShowArchiveMenu(panel);
            });
        }

        private void RefreshMarks()
        {
            _ui.GetUI<ExtraPanel>().MarkNew(kind => kind == ArchiveKind.Music ? _musicNew :
                _archive.TryGetValue(kind, out var list) &&
                list.Any(e => e.Unlocked && !Library.Visited(e.Id)));
        }

        private void ApplyBindings(ExtraPanel panel)
        {
            AddBinding(panel, p => p.BackClicked += BackFromExtra, p => p.BackClicked -= BackFromExtra);
            AddBinding(panel, p => p.TabClicked += SelectExtraTab, p => p.TabClicked -= SelectExtraTab);
            AddCleanup(panel, () => { _sections.Clear(); _archive.Clear(); });
        }

        private void ShowArchiveMenu(ExtraPanel panel)
        {
            _ui.ClosePage(panel);
            _hub = true;
            panel.Show(_section, true);
            RefreshMarks();
        }

        private void BackFromExtra()
        {
            if (_ui.TopPanel is not ExtraPanel panel || _dialog != null) return;
            if (!_hub && _sections.Count > 1) ShowArchiveMenu(panel);
            else ClosePanel();
        }

        private void SelectExtraTab(ArchiveKind kind)
        {
            if (_ui.TopPanel is not ExtraPanel panel || _dialog != null || !_sections.Contains(kind)) return;
            if (!_hub && kind == _section && kind == ArchiveKind.Music) return;
            _section = kind;
            _hub = _favorites = false;
            _archivePage = 0;
            panel.Show(kind, false);
            if (kind == ArchiveKind.Music)
            {
                panel.ShowHint(T("Tab   항목 전환      Esc   뒤로", "Tab   Sections      Esc   Back"));
                _ui.SwitchPage<CGPage>(panel, Presentation<CGPage>(), afterPresented: page =>
                {
                    page.Present(Library, English, _ui.GetUI<TitleScreen>().GetComponent<TitleMusic>());
                    page.FocusFirst();
                    if (KedUIUtil.CurrentFocus() == null) panel.RestoreFocus(kind, false);
                }, afterClosed: page =>
                {
                    ((CGPage)page).StopListening();
                    _musicNew = ClassicMusic.HasNew(Library);
                    RefreshMarks();
                });
                return;
            }

            _ui.SwitchPage<AlbumPage>(panel, Presentation<AlbumPage>(), afterPresented: page =>
            {
                BindView(page, BindArchive);
                _grid = page;
                DrawArchive();
            }, afterClosed: Unbind);

            // 한 편인 작품은 목록 없이 바로 읽는다. 취소하면 감상 입구로 돌아간다.
            if (kind == ArchiveKind.Epilogue && _archive[kind].Count == 1 && _archive[kind][0].Unlocked)
                ReadArchive(_archive[kind][0], true);
        }

        private void BindArchive(AlbumPage page)
        {
            page.ResolvePicture = ArtworkDialog.Picture;
            AddBinding(page, p => p.Open += OpenArchiveItem, p => p.Open -= OpenArchiveItem);
            AddBinding(page, p => p.Like += LikeArchiveItem, p => p.Like -= LikeArchiveItem);
            AddBinding(page, p => p.Turn += TurnArchive, p => p.Turn -= TurnArchive);
            AddBinding(page, p => p.Filter += FilterArchive, p => p.Filter -= FilterArchive);
            AddBinding(page, p => p.ReadNote += ViewedArchiveItem, p => p.ReadNote -= ViewedArchiveItem);
            AddCleanup(page, () =>
            {
                page.Clear();
                page.ResolvePicture = null;
                if (_grid == page) _grid = null;
            });
        }

        private void ReadExtraInput(ExtraPanel owner)
        {
            if (!_hub && Input.GetKeyDown(KeyCode.Tab))
            {
                int direction = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1;
                if (_sections.Count > 1)
                    SelectExtraTab(_sections[(_sections.IndexOf(_section) + direction + _sections.Count) % _sections.Count]);
                return;
            }
            if (!_hub && _grid != null)
            {
                if (Input.GetKeyDown(KeyCode.F)) { _grid.FavoriteFocused(); return; }
                if (Input.GetKeyDown(KeyCode.PageUp)) { TurnArchive(-1); return; }
                if (Input.GetKeyDown(KeyCode.PageDown)) { TurnArchive(1); return; }
            }
            if (KedUIUtil.CurrentFocus() == null && (Input.GetKeyDown(KeyCode.UpArrow) ||
                Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.LeftArrow) ||
                Input.GetKeyDown(KeyCode.RightArrow))) owner.RestoreFocus(_section, _hub);
        }
    }
}
