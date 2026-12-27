using Ked.AssetKeys;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ked.Presentation.Core;
using Ked.Progression;
using Ked.Progression.Save;
using Newtonsoft.Json;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private List<ArchiveEntry> ArchiveEntries(ArchiveKind kind)
        {
            if (Library == null || _story == null) return new();
            if (kind == ArchiveKind.Album) return Library.ArchivePictures(Album(), PlaceName);
            var entries = Library.ArchiveTexts(kind, _story);
            if (kind == ArchiveKind.Epilogue && Library.Bazaar && _story.TryGetChapter("dune_bazaar_01", out var chapter))
            {
                // 기존 견본은 두 결말을 따로 기록한다. 읽지 않은 갈래는 내용과 표제를 모두 감춘다.
                foreach (bool trusted in new[] { true, false })
                {
                    string key = chapter.ChapterId + (trusted ? "/tip" : "/alone");
                    var row = new ArchiveEntry { Id = "bazaar:" + key, Kind = kind, Unlocked = Library.Ended(key) };
                    if (row.Unlocked)
                    {
                        row.Title = trusted ? T("모래 위의 지도", "A map in the sand") : T("등불", "A lantern");
                        row.Subtitle = ChapterName(chapter);
                        row.Pages = new[] { Afterword(trusted) };
                        row.Speakers = new[] { "" };
                    }
                    entries.Add(row);
                }
            }
            return entries;
        }
    }

    public sealed partial class ClassicLibrary
    {
        private const int MaxArchiveBytes = 4 * 1024 * 1024;

        // 작품 폴더에서 한 번 읽는다. 대본을 복제하지 않고 에피소드 ID로 연결한다.
        private sealed class ArchiveData
        {
            public int Version { get; set; }
            public Dictionary<string, string> Album { get; set; }
            public Dictionary<string, SceneCard> Scenes { get; set; }
            public Article[] Notes { get; set; }
            public Article[] Epilogues { get; set; }
        }

        private sealed class SceneCard
        {
            public string Picture { get; set; }
            public float FocusX { get; set; } = .5f;
            public float FocusY { get; set; } = .5f;
            public float Zoom { get; set; } = 1f;
        }

        private sealed class Article
        {
            public string Id { get; set; }
            public string Title { get; set; }
            public string Subtitle { get; set; }
            public string Picture { get; set; }
            public float FocusX { get; set; } = .5f;
            public string Line { get; set; }
            public string Chapter { get; set; }
            public string[] Pages { get; set; }
            public string After { get; set; }
        }

        private ArchiveData _archive = new();

        public void LoadArchive(string gameFolder)
        {
            _archive = new ArchiveData();
            if (string.IsNullOrWhiteSpace(gameFolder)) return;
            try
            {
                var file = new FileInfo(Path.Combine(gameFolder, "archive.json"));
                if (!file.Exists) return;
                if (file.Length > MaxArchiveBytes) throw new InvalidDataException();
                var archive = JsonConvert.DeserializeObject<ArchiveData>(File.ReadAllText(file.FullName));
                if (archive?.Version != 1) throw new InvalidDataException();
                if (archive.Album != null)
                    archive.Album = archive.Album.ToDictionary(pair => AssetKey.Parse(AssetKind.Background, pair.Key).Value,
                        pair => pair.Value, StringComparer.Ordinal);
                _archive = archive;
            }
            catch (Exception e) when (ArchiveError(e) || e is FormatException || e is ArgumentException)
            {
                Debug.LogWarning("[감상] game/archive.json을 확인하세요. 대본에서 읽은 항목만 표시합니다.");
            }
        }

        // ArchiveEntry와 ResolveFile은 assets/ 기준의 실제 표기를 사용한다.
        internal static string BackgroundFile(string key) =>
            ProjectPictures.FindPath(AssetKind.Background, key)?.Substring("assets/".Length);

        internal static Sprite BackgroundArt(string key) =>
            BackgroundFile(key) is string path ? ProjectPictures.ResolveFile(path) : null;

        internal List<ArchiveEntry> ArchivePictures(List<string> keys, Func<string, string> name)
        {
            var results = new List<ArchiveEntry>();
            IEnumerable<string> ordered = keys;
            if (_archive.Album != null)
                ordered = _archive.Album.Keys.Intersect(keys, StringComparer.Ordinal).Union(keys, StringComparer.Ordinal);
            foreach (string key in ordered)
            {
                var row = new ArchiveEntry { Id = "album:" + key, Kind = ArchiveKind.Album, Unlocked = Seen(key) };
                if (row.Unlocked)
                {
                    row.Picture = BackgroundFile(key) ?? "";
                    row.Title = _archive.Album != null && _archive.Album.TryGetValue(key, out string title)
                        && !string.IsNullOrWhiteSpace(title) ? title : name(key);
                }
                results.Add(row);
            }
            return results;
        }

        // 대본에서 본문과 그림 키만 읽는다. 연출 명령을 실행하거나 본편의 진행 상태를 바꾸지 않는다.
        public List<ArchiveEntry> ArchiveTexts(ArchiveKind kind, ScenarioDefinition story)
        {
            var rows = new List<ArchiveEntry>();
            if (story == null || Scripts == null) return rows;
            string Picture(string key) => Seen(key) ? BackgroundFile(key) ?? "" : "";

            if (kind == ArchiveKind.Scenes)
            {
                foreach (var chapter in story.Chapters)
                foreach (var node in chapter.Nodes)
                {
                    if (!Scripts.TryGetEpisode(node.DialogueEntryId, out var episode) || !episode.IsBaked ||
                        episode.Lines.Count == 0 || episode.Lines.Any(l => !l.HasAuthoredId)) continue;
                    var row = new ArchiveEntry
                    {
                        Kind = kind,
                        Id = "scene:" + Uri.EscapeDataString(chapter.ChapterId) + "/" + node.EpisodeId,
                        Unlocked = episode.Lines.All(HasRead)
                    };
                    if (row.Unlocked)
                    {
                        row.Title = string.IsNullOrWhiteSpace(node.Title) ? node.EpisodeId : node.Title;
                        row.Pages = episode.Lines.Select(l => l.Text).ToArray();
                        row.Speakers = episode.Lines.Select(l => l.Speaker ?? "").ToArray();
                        row.Subtitle = row.Pages[0];
                        if (_archive.Scenes != null && _archive.Scenes.TryGetValue(node.EpisodeId, out var card) && card != null)
                        {
                            row.Picture = Picture(card.Picture);
                            if (card.FocusX >= 0f && card.FocusX <= 1f) row.FocusX = card.FocusX;
                            if (card.FocusY >= 0f && card.FocusY <= 1f) row.FocusY = card.FocusY;
                            if (card.Zoom >= 1f && card.Zoom <= 4f) row.Zoom = card.Zoom;
                        }
                        else row.Picture = Picture(FirstPicture(episode));
                    }
                    rows.Add(row);
                }
                return rows;
            }

            bool notes = kind == ArchiveKind.Notes;
            if (!notes && kind != ArchiveKind.Epilogue) return rows;
            var articles = notes ? _archive.Notes : _archive.Epilogues;
            if (articles == null) return rows;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in articles)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Title) ||
                    item.Pages == null || item.Pages.Length == 0 || item.Pages.Any(string.IsNullOrWhiteSpace)) continue;
                bool hasChapter = story.TryGetChapter(item.Chapter, out _);
                if (!notes && !hasChapter) continue;
                bool read = false;
                if (notes || !string.IsNullOrEmpty(item.Line))
                {
                    if (!Scripts.TryFindLine(item.Line, out var line) || !line.HasAuthoredId) continue;
                    read = HasRead(line);
                }
                if (!ids.Add(item.Id)) continue;
                bool ended = hasChapter && Ended(item.Chapter);
                var row = new ArchiveEntry
                {
                    Kind = kind,
                    Id = (notes ? "note:" : "after:") + item.Id,
                    Unlocked = notes ? read : ended && (string.IsNullOrEmpty(item.Line) || read)
                };
                if (row.Unlocked)
                {
                    row.Title = item.Title;
                    row.Subtitle = item.Subtitle ?? "";
                    row.Picture = Picture(item.Picture);
                    if (item.FocusX >= 0f && item.FocusX <= 1f) row.FocusX = item.FocusX;
                    if (notes)
                    {
                        row.Pages = new[] { item.Pages[0] };
                        if (ended && !string.IsNullOrWhiteSpace(item.After))
                        {
                            // 본편에서 먼저 본 인물 소개도 완독 후 새로 추가된 글을 알린다.
                            row.Id = "note-after:" + item.Id;
                            row.Pages = new[] { item.Pages[0], item.After };
                        }
                    }
                    else
                    {
                        row.Pages = item.Pages.ToArray();
                        row.Speakers = row.Pages.Select(SpeakerOf).ToArray();
                    }
                }
                rows.Add(row);
            }
            return rows;
        }

        private static string FirstPicture(EpisodeScript episode)
        {
            foreach (var line in episode.Lines)
            {
                if (line.Anchors == null) continue;
                foreach (var anchor in line.Anchors)
                foreach (var at in anchor.Commands)
                    if (at.Command.Name == "bg_spawn" || at.Command.Name == "bg_sprite")
                        return at.Command.Arg(1);
            }
            return "";
        }

        private static string SpeakerOf(string text)
        {
            int separator = text.IndexOf(": ", StringComparison.Ordinal);
            return separator > 0 && separator <= 24 ? text.Substring(0, separator) : "";
        }

        // 열람과 즐겨찾기는 본편의 읽음·해금 파일과 분리한다. 손상된 파일은 덮어쓰지 않는다.
        private sealed class ArchiveMarks
        {
            public int Version { get; set; }
            public HashSet<string> Visited { get; set; }
            public HashSet<string> Favorites { get; set; }
        }

        private ArchiveMarks _marks;
        private string _marksSnapshot;
        private bool _marksReadOnly;
        private string MarksFile => Path.Combine(Path.GetDirectoryName(_file), "classic", "archive.json");

        private static bool ArchiveError(Exception e) => e is JsonException || e is InvalidDataException ||
            e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
            e is NotSupportedException || e is System.Security.SecurityException;

        private ArchiveMarks Marks
        {
            get
            {
                if (_marks != null) return _marks;
                _marks = new ArchiveMarks { Version = 1, Visited = new(), Favorites = new() };
                try
                {
                    var file = new FileInfo(MarksFile);
                    if (!file.Exists) return _marks;
                    if (file.Length > MaxArchiveBytes) throw new InvalidDataException();
                    _marksSnapshot = File.ReadAllText(file.FullName);
                    var marks = JsonConvert.DeserializeObject<ArchiveMarks>(_marksSnapshot);
                    if (marks?.Version != 1 || marks.Visited == null || marks.Favorites == null ||
                        marks.Visited.Any(string.IsNullOrWhiteSpace) || marks.Favorites.Any(string.IsNullOrWhiteSpace))
                        throw new InvalidDataException();
                    _marks = marks;
                }
                catch (Exception e) when (ArchiveError(e))
                {
                    _marksReadOnly = true;
                    Debug.LogWarning("[감상] 열람 기록과 즐겨찾기 파일을 읽지 못해 원본을 보존합니다.");
                }
                return _marks;
            }
        }

        public bool Visited(string id) => Marks.Visited.Contains(id);
        public bool Favorite(string id) => Marks.Favorites.Contains(id);
        public bool MarkVisited(string id) => SetMark(Marks.Visited, id, true);
        public bool ToggleFavorite(string id) => SetMark(Marks.Favorites, id, !Favorite(id));

        private bool SetMark(HashSet<string> set, string id, bool value)
        {
            if (_marksReadOnly || string.IsNullOrWhiteSpace(id)) return false;
            if (set.Contains(id) == value) return true;
            if (value) set.Add(id); else set.Remove(id);
            try
            {
                var file = new FileInfo(MarksFile);
                if (file.Exists != (_marksSnapshot != null) ||
                    (file.Exists && (file.Length > MaxArchiveBytes || File.ReadAllText(MarksFile) != _marksSnapshot)))
                    throw new InvalidDataException();
                string json = JsonConvert.SerializeObject(_marks);
                if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxArchiveBytes) throw new InvalidDataException();
                AtomicFile.WriteAllText(MarksFile, json);
                _marksSnapshot = json;
                return true;
            }
            catch (Exception e) when (ArchiveError(e))
            {
                if (value) set.Remove(id); else set.Add(id);
                Debug.LogWarning("[감상] 열람 기록이나 즐겨찾기를 저장하지 못했습니다.");
                return false;
            }
        }
    }
}
