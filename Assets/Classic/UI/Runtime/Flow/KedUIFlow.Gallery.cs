using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private string PlaceName(string key)
        {
            if (!Library.Bazaar) return key.Replace('_', ' ');
            return key switch
            {
                "bazaar_street_day" => T("모래 시장", "Dune Bazaar"),
                "dune_day" => T("한낮의 모래 언덕", "Dunes at noon"),
                "dune_dusk" => T("해 질 무렵", "At dusk"),
                "tent_inside_day" => T("상회의 천막", "Merchant tent"),
                "tunnel_inside" => T("옛 물길", "Old waterway"),
                _ => key.Replace('_', ' ')
            };
        }

        private List<string> Album()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in Library.Scripts.LineIds)
            {
                if (!Library.Scripts.TryFindLine(id, out var line) || line.Anchors == null) continue;
                foreach (var anchor in line.Anchors)
                    foreach (var at in anchor.Commands)
                        if (at.Command.Name == "bg_spawn" || at.Command.Name == "bg_sprite")
                            keys.Add(at.Command.Arg(1));
            }
            var available = new HashSet<string>(ProjectPictures.Files, StringComparer.OrdinalIgnoreCase);
            return keys.Where(k => !string.IsNullOrEmpty(k) && available.Contains("backgrounds/" + k + ".png"))
                .OrderBy(k => k, StringComparer.Ordinal).ToList();
        }

        private string Afterword(bool trusted) => trusted
            ? T("여행자는 모래 위에 샛길을 그렸다.\n마루는 바람이 지우기 전에 지도를 베꼈다.",
                "The traveler drew a path in the sand.\nMaru copied it before the wind could erase it.")
            : T("해가 지자 마루는 등불을 챙겼다.\n아무도 가르쳐 주지 않은 길을 찾으러 갈 참이었다.",
                "At dusk, Maru packed a lantern.\nIt was time to find a way through.");

        private List<ArchiveEntry> VisibleArchive() => _favorites
            ? _archive[_section].Where(e => e.Unlocked && Library.Favorite(e.Id)).ToList()
            : _archive[_section];

        private int ArchiveCapacity => _section == ArchiveKind.Album ? 6 : _section == ArchiveKind.Notes ? 3 : 4;

        private void DrawArchive(string focus = null)
        {
            var panel = _ui.GetUI<ExtraPanel>();
            var all = _archive[_section];
            var rows = VisibleArchive();
            int size = ArchiveCapacity;
            int pages = Math.Max(1, (rows.Count + size - 1) / size);
            _archivePage = Mathf.Clamp(_archivePage, 0, pages - 1);
            int start = size * _archivePage;
            string title = _section switch
            {
                ArchiveKind.Album => T("일러스트", "Illustrations"),
                ArchiveKind.Scenes => T("장면 다시 보기", "Read again"),
                ArchiveKind.Notes => T("인물과 용어", "People and places"),
                _ => T("후일담", "Epilogues")
            };
            string count = _favorites ? T("즐겨찾기", "Favorites") + $"    {rows.Count:00}" :
                title + $"     {all.Count(e => e.Unlocked):00}   /   {all.Count:00}";
            bool filters = _section is ArchiveKind.Album or ArchiveKind.Scenes;
            panel.ShowHint((filters ? T("F   즐겨찾기      ", "F   Favorite      ") : "") +
                (pages > 1 ? T("PgUp / PgDn   페이지      ", "PgUp / PgDn   Page      ") : "") +
                T("Tab   항목 전환      Esc   뒤로", "Tab   Sections      Esc   Back"));
            _grid.Present(_section, rows.Skip(start).Take(size).ToArray(), start, _archivePage, pages, count,
                _favorites, English, Library.Visited, Library.Favorite, focus);
            if (KedUIUtil.CurrentFocus() == null) panel.RestoreFocus(_section, false);
        }

        private void TurnArchive(int step)
        {
            int target = _archivePage + step;
            if (target < 0 || target * ArchiveCapacity >= VisibleArchive().Count) return;
            _archivePage = target;
            DrawArchive();
        }

        private void FilterArchive(bool favorites)
        {
            _favorites = favorites;
            _archivePage = 0;
            DrawArchive();
        }

        private void ArchiveWriteWarning() => _ui.GetUI<ExtraPanel>().ShowHint(
            T("감상 기록을 저장하지 못했습니다. 저장 폴더를 확인하세요.", "Could not save gallery changes. Check the save folder."));

        private void LikeArchiveItem(ArchiveEntry entry)
        {
            if (!entry.Unlocked || entry.Kind is not (ArchiveKind.Album or ArchiveKind.Scenes)) return;
            if (!Library.ToggleFavorite(entry.Id)) { ArchiveWriteWarning(); return; }
            DrawArchive(entry.Id);
        }

        private void ViewedArchiveItem(ArchiveEntry entry)
        {
            if (!entry.Unlocked || Library.Visited(entry.Id)) return;
            if (!Library.MarkVisited(entry.Id)) { ArchiveWriteWarning(); return; }
            RefreshMarks();
        }

        private void OpenArchiveItem(ArchiveEntry entry) => ReadArchive(entry, false);

        private void ReadArchive(ArchiveEntry entry, bool direct)
        {
            if (!entry.Unlocked || _dialog != null || _ui.TopPanel is not ExtraPanel) return;
            var current = entry;
            bool failed = false;
            void Viewed(ArchiveEntry row)
            {
                current = row;
                ViewedArchiveItem(row);
                failed |= !Library.Visited(row.Id);
            }
            void Back()
            {
                CloseDialog();
                if (direct) { BackFromExtra(); return; }
                // 확대 화면에서 옮겨 간 마지막 그림의 페이지와 초점을 같이 복원한다.
                int index = VisibleArchive().IndexOf(current);
                if (index >= 0) _archivePage = index / ArchiveCapacity;
                DrawArchive(current.Id);
                if (failed) ArchiveWriteWarning();
            }
            if (entry.Kind == ArchiveKind.Album)
            {
                var photos = VisibleArchive().Where(e => e.Unlocked).ToArray();
                Dialog<ArtworkDialog>(entry.Title, Back).Present(photos, Array.IndexOf(photos, entry), English, Viewed, Back);
            }
            else
            {
                Viewed(entry);
                Dialog<EpilogueDialog>(entry.Title, Back).Present(entry, English, Back);
            }
        }
    }
}
