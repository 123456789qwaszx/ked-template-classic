using System;
using System.IO;
using Ked.Presentation.Core;
using Ked.Samples.UI;
using NUnit.Framework;

namespace Ked.Classic.Tests
{
    public sealed class ClassicFinishTests
    {
        private const string Chapter = "chapter";
        private const string Route = Chapter + "/alone";
        private string _root;
        private string FilePath => Path.Combine(_root, "reading.json");

        private ClassicLibrary Open() => new ClassicLibrary(_root, null, null, "test", "test", false);

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "classic-finish-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        private static EpisodeLine ReadPicture(ClassicLibrary library)
        {
            const string text = "title: test\n---\n<<at in bg_spawn bg_main booth stage00>>\n" +
                                "서하: [beat=in/]듣고 있어. #line:last\n===\n";
            var line = EpisodeScriptReader.Read(text, "test.yarn")[0].Lines[0];
            library.Enter(line, true);
            library.Shown(false);
            return line;
        }

        [Test]
        public void FailedFinishCannotLeakThroughReadingFlushAndCanBeRetried()
        {
            var library = Open();
            var line = ReadPicture(library);
            Directory.CreateDirectory(FilePath);
            Assert.That(library.TryFinish(Chapter, Route), Is.False);
            Assert.That(library.Ended(Chapter) || library.Ended(Route), Is.False);
            Assert.That(Directory.GetFiles(_root, "*.tmp"), Is.Empty);

            Directory.Delete(FilePath);
            library.Flush(true);
            var reloaded = Open();
            reloaded.Enter(line, true);
            Assert.That(reloaded.WasRead && reloaded.Seen("booth"), Is.True);
            Assert.That(reloaded.Ended(Chapter) || reloaded.Ended(Route), Is.False);

            Assert.That(library.TryFinish(Chapter, Route), Is.True);
            reloaded = Open();
            Assert.That(reloaded.Ended(Chapter) && reloaded.Ended(Route), Is.True);
            Assert.That(reloaded.Seen("booth"), Is.True);
        }

        [Test]
        public void AnotherRouteRetainsPreviousEndingAndPendingReads()
        {
            const string first = Chapter + "/tip";
            var library = Open();
            library.Finish(Chapter);
            Assert.That(library.TryFinish(Chapter, first), Is.True);
            var line = ReadPicture(library);
            Assert.That(library.TryFinish(Chapter, Route), Is.True);
            var reloaded = Open();
            reloaded.Enter(line, true);
            Assert.That(reloaded.WasRead && reloaded.Seen("booth"), Is.True);
            Assert.That(reloaded.Ended(Chapter) && reloaded.Ended(first) && reloaded.Ended(Route), Is.True);
        }

        [Test]
        public void RepeatedFinishSavesNewReadsWithoutAddingDuplicateEntries()
        {
            var library = Open();
            Assert.That(library.TryFinish(Chapter), Is.True);
            ReadPicture(library);
            Assert.That(library.TryFinish(Chapter), Is.True);
            Assert.That(Open().Seen("booth"), Is.True);
            var original = File.ReadAllText(FilePath);
            Assert.That(library.TryFinish(Chapter), Is.True);
            Assert.That(File.ReadAllText(FilePath), Is.EqualTo(original));
        }

        [Test]
        public void InvalidIdsCannotCommitPartialEndings()
        {
            var library = Open();
            Assert.That(library.TryFinish("", Route), Is.False);
            Assert.That(library.TryFinish(Chapter, " "), Is.False);
            Assert.That(library.Ended(Chapter) || library.Ended(Route), Is.False);
            Assert.That(File.Exists(FilePath), Is.False);
        }
    }
}
