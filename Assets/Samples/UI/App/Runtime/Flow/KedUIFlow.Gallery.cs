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
            var frame = Dialog(PlaceName(key), 1336, 858, CloseDialog);
            var picture = Box(frame, "Artwork", new Rect(28, 82, 1280, 720)).gameObject.AddComponent<Image>();
            picture.sprite = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, key);
            picture.preserveAspect = true;
            ActionButton(frame, new Rect(1128, 20, 180, 50), T("닫기", "Close"), CloseDialog).Select();
        }

        private void Gallery(Component page, bool endings, int first = 0)
        {
            if (Library == null) return;
            var info = KedUIUtil.FindChild<Transform>(page, endings ? "CGInfo" : "AlbumInfo");
            if (info != null) info.gameObject.SetActive(false);
            Clear(page.transform, "ClassicGallery");
            var grid = Box(page.transform, "ClassicGallery", new Rect(36, 94, 1400, 590));
            var keys = endings ? _story.Chapters.Select(c => c.ChapterId).ToList() : Album();
            bool IsOpen(string key) => endings ? Library.Ended(key) : Library.Seen(key);
            Label(grid, new Rect(0, 0, 710, 40), T("열람 가능", "Unlocked") + $"     {keys.Count(IsOpen)} / {keys.Count}", 19, Ink);
            for (int i = first; i < Math.Min(first + 6, keys.Count); i++)
            {
                int n = i - first;
                string key = keys[i];
                bool open = IsOpen(key);
                string title = endings ? ChapterName(_story.Chapters[i]) : PlaceName(key);
                var tile = Box(grid, "Tile", new Rect(474 * (n % 3), 54 + 254 * (n / 3), 448, 236));
                var image = tile.gameObject.AddComponent<Image>();
                image.color = open ? Teal : Ink;
                if (open && !endings)
                {
                    var art = Box(tile, "Preview", new Rect(0, 0, 448, 184)).gameObject.AddComponent<Image>();
                    art.sprite = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, key);
                    art.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    if (art.sprite != null) art.GetComponent<AspectRatioFitter>().aspectRatio = art.sprite.rect.width / art.sprite.rect.height;
                    tile.gameObject.AddComponent<RectMask2D>();
                    art.raycastTarget = false;
                }
                else Label(tile, new Rect(24, 36, 400, 116),
                    open ? title : T("아직 열리지 않았습니다", "Locked"), 25, Paper, TextAlignmentOptions.Center);
                if (open)
                    ActionButton(tile, new Rect(0, 182, 448, 54), endings ? T("후일담 보기", "Read epilogue") : title,
                        () => { if (endings) Epilogue(key, title); else OpenPicture(key); });
                else Label(tile, new Rect(24, 182, 400, 50), $"{i+1:00}", 18, Paper, TextAlignmentOptions.Center);
            }
            if (first > 0) ActionButton(grid, new Rect(980, 0, 194, 42), T("이전", "Previous"), () => Gallery(page, endings, first - 6));
            if (first + 6 < keys.Count) ActionButton(grid, new Rect(1190, 0, 208, 42), T("다음", "Next"), () => Gallery(page, endings, first + 6));
        }

        private string Afterword(bool trusted) => trusted
            ? T("여행자는 모래 위에 샛길을 그렸다.\n마루는 바람이 지우기 전에 지도를 베꼈다.",
                "The traveler drew a path in the sand.\nMaru copied it before the wind could erase it.")
            : T("해가 지자 마루는 등불을 챙겼다.\n아무도 가르쳐 주지 않은 길을 찾으러 갈 참이었다.",
                "At dusk, Maru packed a lantern.\nIt was time to find a way through.");

        private void Epilogue(string key, string title)
        {
            var card = Dialog(title, 810, 484, CloseDialog);
            string text = T("이 장을 끝까지 읽었습니다.", "Chapter completed.");
            if (Library.Bazaar && key == "dune_bazaar_01")
            {
                var versions = new List<string>();
                if (Library.Ended(key + "/tip")) versions.Add(Afterword(true));
                if (Library.Ended(key + "/alone")) versions.Add(Afterword(false));
                if (versions.Count > 0) text = string.Join("\n\n", versions);
            }
            Label(card, new Rect(40, 90, 730, 240), text, 24, Ink, TextAlignmentOptions.Center);
            Label(card, new Rect(40, 356, 730, 66), Library.Title + "\nKED Classic    ·    Noto Sans KR", 17, Teal);
            ActionButton(card, new Rect(574, 378, 192, 56), T("닫기", "Close"), CloseDialog).Select();
        }
    }
}
