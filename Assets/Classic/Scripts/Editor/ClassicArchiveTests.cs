using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ked.Progression;
using Ked.ProjectUI;
using Ked.Samples.UI;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

namespace Ked.Classic.Tests
{
    public sealed class ClassicArchiveTests
    {
        private string _folder;
        private DialogueScriptAsset _asset;
        private ScenarioDefinition _story;
        private ClassicLibrary _library;
        private string _game;

        private ClassicLibrary Open()
        {
            var library = new ClassicLibrary(_folder, new ScriptCatalog(new[] { _asset }), null, "test", "test", false);
            library.LoadArchive(_game);
            return library;
        }

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "classic-archive-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _game = Path.Combine(Application.dataPath, "..", "summer-project", "game");
            string scene = Path.Combine(_game, "script", "summer_frequency_01");
            string source = scene + "_booth.yarn";
            _asset = DialogueScriptAsset.FromSource(source, File.ReadAllText(source), new List<string>(), new List<string>());
            var chapter = ProgressionLoader.Load(JsonConvert.DeserializeObject<ChapterProgressionDto>(
                File.ReadAllText(scene + ".progression.json"))).Chapter;
            _story = new ScenarioDefinition("summer", "여름 주파수", chapter.ChapterId, new[] { chapter });
            _library = Open();
        }

        [TearDown]
        public void TearDown()
        {
            if (_asset != null) UnityEngine.Object.DestroyImmediate(_asset);
            Directory.Delete(_folder, true);
        }

        [Test]
        public void DeepProjectLoadsDialogueArtAudioAndSettings()
        {
            // Keep each component short. Only the absolute file names exceed MAX_PATH.
            string root = _folder;
            while (root.Length < 250) root = Path.Combine(root, "긴 경로 0123456789");
            string ioRoot = ProjectFilePath.ForIO(root);
            Assert.AreEqual(ioRoot, ProjectFilePath.ForIO(ioRoot));
            string game = Path.Combine(ioRoot, "game");
            string assets = Path.Combine(ioRoot, "assets");
            string ui = Path.Combine(game, "ui");
            string source = Path.GetDirectoryName(_game);
            string picture = Path.Combine(source, "assets", "backgrounds", "booth.png");
            string audio = Path.Combine(source, "assets", "audio", "shore.wav");
            string Copy(string from, string to)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.WriteAllBytes(to, File.ReadAllBytes(from));
                return to;
            }

            try
            {
                Copy(picture, Path.Combine(assets, "backgrounds", "School", "Room.PNG"));
                Copy(picture, Path.Combine(assets, "title", "logo.png"));
                Copy(audio, Path.Combine(assets, "audio", "sound", "shore.wav"));
                foreach (string name in new[] { "archive.json", "ending.json" })
                    Copy(Path.Combine(_game, name), Path.Combine(game, name));

                using var sha = System.Security.Cryptography.SHA256.Create();
                string hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(picture)))
                    .Replace("-", "").ToLowerInvariant();
                string png = Copy(picture, Path.Combine(ui, "images", hash + ".png"));
                File.WriteAllText(Path.Combine(ui, "overrides.json"), JsonConvert.SerializeObject(new {
                    formatVersion = 1, dialogue = new { bottom = 112, image = "game/ui/images/" + hash + ".png" }
                }));
                var design = DialogueDesign.Read(root);
                Assert.IsTrue(design.Valid, design.Reason);
                Assert.AreEqual(112, design.Bottom);
                Assert.AreEqual("game/ui/images/" + hash + ".png", design.ImageKey);
                Assert.AreSame(design, DialogueDesign.Read(root, design));
                File.WriteAllBytes(png, new byte[] { 0 });
                Assert.IsFalse(DialogueDesign.Read(root, design).Valid);
                File.Delete(png);
                Assert.IsFalse(DialogueDesign.Read(root).Valid);

                ProjectPictures.UseFolder(assets);
                ProjectSounds.UseFolder(assets);
                Assert.IsNotNull(ProjectPictures.Resolve("backgrounds", "school/room"));
                Assert.IsNotNull(ProjectPictures.ResolveFile("title/logo.png"));
                Assert.IsNotNull(ProjectSounds.Resolve("sound/shore"));
                Assert.AreEqual("reply", EndingCredits.Load(game)?.Music);
                _library.LoadArchive(game);
                Assert.AreEqual(3, _library.ArchiveTexts(ArchiveKind.Notes, _story).Count());
            }
            finally
            {
                ProjectPictures.Close();
                ProjectSounds.Close();
                if (Directory.Exists(ioRoot)) Directory.Delete(ioRoot, true);
            }
        }

        private void Read(int first, int last)
        {
            for (int i = first; i <= last; i++)
            {
                Assert.That(_library.Scripts.TryFindLine($"line:sf01_{i:000}", out var line), Is.True);
                _library.Enter(line, true);
                _library.Shown(false);
            }
        }

        [TestCase(7)]
        [TestCase(10)]
        public void BothRoutesRevealTheCreditsPictureOnlyOnTheFinalLine(int branch)
        {
            Read(1, 6);
            Read(branch, branch + 2);
            Read(13, 15);
            Assert.IsTrue(_library.Seen("booth_listen"));
            Assert.IsFalse(_library.Seen("booth"));
            Read(16, 16);
            Assert.IsTrue(_library.Seen("booth"));
            var ending = EndingCredits.Load(_game);
            Assert.IsNotNull(ending);
            Assert.AreEqual(2, ending.PageCount);
            Assert.AreEqual("evening", ending.Picture);
            Assert.IsFalse(_library.Seen(ending.Picture));
            Read(17, 17);
            Assert.IsTrue(_library.TryFinish(_story.StartChapterId));
            var reopened = Open();
            Assert.IsTrue(reopened.Ended(_story.StartChapterId));
            Assert.IsTrue(reopened.Seen(ending.Picture));
            Assert.AreEqual(3, reopened.ArchiveTexts(ArchiveKind.Scenes, _story).Count(row => row.Unlocked));
        }

        [Test]
        public void UnreadRouteAndPartiallyReadSceneHideTheirTextAndArt()
        {
            Read(1, 9);
            Read(13, 16);
            var rows = _library.ArchiveTexts(ArchiveKind.Scenes, _story);
            Assert.That(rows.Count, Is.EqualTo(4));
            Assert.That(rows.Select(r => r.Unlocked), Is.EqualTo(new[] { true, true, false, false }));
            Assert.That(rows[0].Pages.Length, Is.EqualTo(6));
            Assert.That(rows[1].Zoom, Is.EqualTo(1.65f).Within(.01f));
            Assert.That(rows[2].Zoom, Is.EqualTo(1f));
            Assert.That(rows[0].Speakers[0], Is.EqualTo("서하"));
            Assert.That(rows[0].Pages[0], Does.StartWith("서하: 잠깐"));
            foreach (var row in rows.Where(r => !r.Unlocked))
            {
                Assert.That(row.Title + row.Subtitle + row.Picture, Is.Empty);
                Assert.That(row.Pages, Is.Empty);
            }

            Read(17, 17);
            _library.Flush(true);
            var reloaded = Open().ArchiveTexts(ArchiveKind.Scenes, _story);
            Assert.That(reloaded.Select(r => r.Unlocked), Is.EqualTo(new[] { true, true, false, true }));
            Assert.That(reloaded.Select(r => r.Id), Is.EqualTo(rows.Select(r => r.Id)));
        }

        [Test]
        public void NotesUseReadLinesAndCompletionOnlyAddsTheAfterword()
        {
            Read(1, 1);
            var notes = _library.ArchiveTexts(ArchiveKind.Notes, _story);
            Assert.That(notes.Select(r => r.Unlocked), Is.EqualTo(new[] { true, false, false }));
            Assert.That(notes[0].Pages, Has.Length.EqualTo(1));
            Assert.That(notes[0].FocusX, Is.EqualTo(.72f).Within(.001f));
            Assert.That(_library.MarkVisited(notes[0].Id), Is.True);
            Assert.That(_library.ArchiveTexts(ArchiveKind.Epilogue, _story).Single().Pages, Is.Empty);
            _library.Finish(_story.StartChapterId);
            var reopened = Open();
            var updated = reopened.ArchiveTexts(ArchiveKind.Notes, _story);
            Assert.That(updated[0].Pages, Has.Length.EqualTo(2));
            Assert.That(reopened.Visited(updated[0].Id), Is.False);
            Assert.That(updated[1].Pages, Is.Empty);
            var ending = reopened.ArchiveTexts(ArchiveKind.Epilogue, _story).Single();
            Assert.That(ending.Unlocked, Is.True);
            Assert.That(ending.Pages, Has.Length.EqualTo(5));
            Assert.That(ending.Speakers[1], Is.EqualTo("서하"));
        }

        [Test]
        public void MissingArchiveKeepsScriptScenesWithoutCreatingExtraChapters()
        {
            _library.LoadArchive(_folder);
            Assert.That(_library.ArchiveTexts(ArchiveKind.Epilogue, _story), Is.Empty);
            Assert.That(_library.ArchiveTexts(ArchiveKind.Notes, _story), Is.Empty);
            Assert.That(_library.ArchiveTexts(ArchiveKind.Scenes, _story), Has.Count.EqualTo(4));
        }

        [Test]
        public void RevisedLineLocksItsSceneAndPreviewUntilReadAgain()
        {
            Read(1, 6);
            Assert.That(_library.ArchiveTexts(ArchiveKind.Scenes, _story)[0].Unlocked, Is.True);
            Assert.That(_library.Scripts.TryFindLine("line:sf01_002", out var changed), Is.True);
            changed.Text += " (수정)";
            var row = _library.ArchiveTexts(ArchiveKind.Scenes, _story)[0];
            Assert.That(row.Unlocked, Is.False);
            Assert.That(row.Pages, Is.Empty);
            Read(2, 2);
            Assert.That(_library.ArchiveTexts(ArchiveKind.Scenes, _story)[0].Pages[1], Does.EndWith("(수정)"));
        }

        [Test]
        public void AuthoredRouteNeedsBothItsOwnLineAndTheEnding()
        {
            const string config = "{\"version\":1,\"epilogues\":[{\"id\":\"route\",\"title\":\"원고\"," +
                "\"chapter\":\"summer_frequency_01\",\"line\":\"line:sf01_007\",\"pages\":[\"다음 날\"]}]}";
            File.WriteAllText(Path.Combine(_folder, "archive.json"), config);
            _library.LoadArchive(_folder);
            ArchiveEntry Row() => _library.ArchiveTexts(ArchiveKind.Epilogue, _story).Single();
            Read(10, 12);
            _library.Finish(_story.StartChapterId);
            Assert.That(Row().Unlocked, Is.False);
            Read(7, 9);
            Assert.That(Row().Unlocked, Is.True);
        }

        [Test]
        public void MarksArePersistentAndNeverChangeStoryProgress()
        {
            var key = _library.ArchiveTexts(ArchiveKind.Scenes, _story)[0].Id;
            Assert.That(_library.ToggleFavorite(key), Is.True);
            Assert.That(_library.Visited(key), Is.False);
            Assert.That(_library.MarkVisited(key), Is.True);
            var reloaded = Open();
            Assert.That(reloaded.Favorite(key) && reloaded.Visited(key), Is.True);
            Assert.That(reloaded.ToggleFavorite(key), Is.True);
            Assert.That(Open().Favorite(key), Is.False);
            Assert.That(Open().Visited(key), Is.True);
            Assert.That(Open().ArchiveTexts(ArchiveKind.Scenes, _story).All(row => !row.Unlocked), Is.True);
            Assert.That(Directory.GetFiles(_folder, "*", SearchOption.AllDirectories),
                Is.EquivalentTo(new[] { Path.Combine(_folder, "classic", "archive.json") }));
        }

        [Test]
        public void StaleMarksCannotReplaceNewerData()
        {
            Assert.That(_library.MarkVisited("scene:1"), Is.True);
            Assert.That(Open().ToggleFavorite("scene:1"), Is.True);
            Assert.That(_library.ToggleFavorite("scene:2"), Is.False);
            Assert.That(_library.Favorite("scene:2"), Is.False);
            Assert.That(Open().Favorite("scene:1"), Is.True);
        }

        [TestCase("{broken")]
        [TestCase("{\"Version\":2,\"Favorites\":[],\"Visited\":[]}")]
        [TestCase("{\"Version\":1,\"Favorites\":null,\"Visited\":[]}")]
        public void InvalidMarksAreNeverOverwritten(string original)
        {
            string path = Path.Combine(_folder, "classic", "archive.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, original);
            Assert.That(_library.MarkVisited("scene:1"), Is.False);
            Assert.That(_library.ToggleFavorite("scene:1"), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(original));
        }
    }
}
