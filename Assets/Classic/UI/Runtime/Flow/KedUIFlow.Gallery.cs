using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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

        private void OpenPicture(string key)
        {
            var view = Controls.picture;
            Dialog(view, PlaceName(key), CloseDialog);
            view.art.sprite = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, key);
            Bind(view.close, T("닫기", "Close"), CloseDialog).Select();
        }

        private void Gallery(Component page, bool endings, int first = 0)
        {
            if (Library == null) return;
            var info = KedUIUtil.FindChild<Transform>(page, endings ? "CGInfo" : "AlbumInfo");
            if (info != null) info.gameObject.SetActive(false);
            var grid = endings ? Controls.endings : Controls.album;
            grid.root.SetActive(true);
            var keys = endings ? _story.Chapters.Select(c => c.ChapterId).ToList() : Album();
            bool IsOpen(string key) => endings ? Library.Ended(key) : Library.Seen(key);
            grid.count.text = T("열람 가능", "Unlocked") + $"     {keys.Count(IsOpen)} / {keys.Count}";
            for (int n = 0; n < grid.tiles.Length; n++)
            {
                var tile = grid.tiles[n];
                int i = first + n;
                tile.root.SetActive(i < keys.Count);
                tile.preview.sprite = null;
                if (i >= keys.Count) continue;

                string key = keys[i];
                bool open = IsOpen(key);
                string title = endings ? ChapterName(_story.Chapters[i]) : PlaceName(key);
                tile.unlocked.SetActive(open);
                if (open && !endings)
                    tile.preview.sprite = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, key);
                tile.preview.gameObject.SetActive(tile.preview.sprite != null);
                tile.title.gameObject.SetActive(tile.preview.sprite == null);
                tile.title.text = open ? title : T("아직 열리지 않았습니다", "Locked");
                tile.number.gameObject.SetActive(!open);
                tile.number.text = $"{i + 1:00}";
                tile.open.gameObject.SetActive(open);
                if (open)
                    Bind(tile.open, endings ? T("후일담 보기", "Read epilogue") : title,
                        () => { if (endings) Epilogue(key, title); else OpenPicture(key); });
            }
            PageButtons(grid.prev, grid.next, first, grid.tiles.Length, keys.Count, start => Gallery(page, endings, start));
        }

        private string Afterword(bool trusted) => trusted
            ? T("여행자는 모래 위에 샛길을 그렸다.\n마루는 바람이 지우기 전에 지도를 베꼈다.",
                "The traveler drew a path in the sand.\nMaru copied it before the wind could erase it.")
            : T("해가 지자 마루는 등불을 챙겼다.\n아무도 가르쳐 주지 않은 길을 찾으러 갈 참이었다.",
                "At dusk, Maru packed a lantern.\nIt was time to find a way through.");

        private void Epilogue(string key, string title)
        {
            var view = Controls.epilogue;
            Dialog(view, title, CloseDialog);
            string text = T("이 장을 끝까지 읽었습니다.", "Chapter completed.");
            if (Library.Bazaar && key == "dune_bazaar_01")
            {
                var versions = new List<string>();
                if (Library.Ended(key + "/tip")) versions.Add(Afterword(true));
                if (Library.Ended(key + "/alone")) versions.Add(Afterword(false));
                if (versions.Count > 0) text = string.Join("\n\n", versions);
            }
            view.body.text = text;
            view.credit.text = Library.Title + "\nKED Classic    ·    Noto Sans KR";
            Bind(view.close, T("닫기", "Close"), CloseDialog).Select();
        }
    }
}
