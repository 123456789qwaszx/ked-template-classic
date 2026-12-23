using System;
using System.Collections.Generic;
using System.Linq;

namespace Ked.Samples.UI
{
    // 음악실에는 타이틀과 대본에 쓰인 BGM만 둔다. 효과음과 음성을 파일명으로 노출하지 않는다.
    public static class ClassicMusic
    {
        public static bool Available(ClassicLibrary library) => Tracks(library, false).Count != 0;

        public static bool HasNew(ClassicLibrary library) => Tracks(library, false).Any(t => t.Unlocked && t.Fresh);

        public static void Present(this CGPage page, ClassicLibrary library, bool english, TitleMusic titleMusic)
            => page.ShowTracks(Tracks(library, english), english, titleMusic);

        private static List<CGPage.Track> Tracks(ClassicLibrary library, bool english)
        {
            var result = new List<CGPage.Track>();
            if (library?.Scripts == null) return result;
            var found = new Dictionary<string, CGPage.Track>(StringComparer.OrdinalIgnoreCase);
            var files = new HashSet<string>(ProjectSounds.Files, StringComparer.OrdinalIgnoreCase);
            if (files.Count == 0) return result;
            bool summer = library.Scripts.TryGetEpisode("summer_frequency_01_booth_01", out _);
            string T(string ko, string en) => english ? en : ko;

            void Add(string key, string title, string genre, bool unlocked, string art = null, bool crop = false)
            {
                if (string.IsNullOrEmpty(key)) return;
                key = key.Replace('\\', '/').ToLowerInvariant();
                if (!key.StartsWith("audio/", StringComparison.Ordinal) || key.Length == "audio/".Length ||
                    !files.Contains(key + ProjectSounds.SoundExtension)) return;
                if (found.TryGetValue(key, out var prior))
                {
                    prior.Unlocked |= unlocked;
                    return;
                }
                string id = "music/" + key;
                string custom = "music/" + key.Substring("audio/".Length) + ".png";
                bool hasCustom = ProjectPictures.Files.Contains(custom);
                string picture = hasCustom ? custom : art != null && ProjectPictures.Files.Contains(art) ?
                    art : "backgrounds/cover.png";
                var track = new CGPage.Track
                {
                    Title = title,
                    Genre = genre,
                    Unlocked = unlocked,
                    Fresh = !library.Visited(id),
                    Listen = () => library.MarkVisited(id),
                    Load = () => ProjectSounds.Resolve(key),
                    Cover = () => ProjectPictures.Files.Contains(picture) ? ProjectPictures.ResolveFile(picture) : null,
                    RadioCrop = crop && !hasCustom && picture == art
                };
                found.Add(key, track);
                result.Add(track);
            }

            string theme = T("타이틀 테마", "Title theme");
            string score = T("배경 음악", "Background music");
            Add("audio/title", library.Title, theme, true);
            if (summer)
            {
                bool isTitle = !files.Contains("audio/title.wav");
                Add("audio/shore", T("파도가 닿는 창가", "Waves at the Window"), isTitle ? theme : score,
                    isTitle, "backgrounds/booth_listen.png", true);
                Add("audio/reply", T("답장이 왔어요", "A Reply"), T("완독 특전", "After the final chapter"),
                    library.Ended("summer_frequency_01"), "backgrounds/booth.png");
            }
            foreach (string id in library.Scripts.LineIds)
            {
                if (!library.Scripts.TryFindLine(id, out var line) || line.Anchors == null) continue;
                foreach (var anchor in line.Anchors)
                foreach (var at in anchor.Commands)
                {
                    if (at.Command.Name != "bgm") continue;
                    string key = at.Command.Arg(0)?.Replace('\\', '/');
                    if (string.IsNullOrEmpty(key)) continue;
                    Add(key, key.Substring(key.LastIndexOf('/') + 1).Replace('_', ' '), score, library.HasRead(line));
                }
            }
            return result;
        }
    }
}
