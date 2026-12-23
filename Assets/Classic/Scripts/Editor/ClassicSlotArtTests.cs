using System;
using System.IO;
using Ked.Samples.UI;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

namespace Ked.Classic.Tests
{
    public sealed class ClassicSlotArtTests
    {
        private ClassicLibrary _library;
        private string _root;
        private string _folder;
        private static string Key() => Guid.NewGuid().ToString("N");

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "classic-art-" + Key());
            _folder = Path.Combine(_root, "classic", "thumbs");
            Directory.CreateDirectory(_folder);
            _library = new ClassicLibrary(_root, null, null, "test", "test", false);
        }

        [TearDown]
        public void TearDown()
        {
            _library.ReleaseSlotArt();
            Directory.Delete(_root, true);
        }

        [Test]
        public void MissingStageAndForeignKeysNeverProvideArt()
        {
            string key = Key();
            _library.SlotStage = () => new PresentationStage();
            _library.SaveSlotArt(key);
            Assert.That(_library.CurrentSlotArt(), Is.Null);
            Assert.That(_library.SlotArt(key), Is.Null);
            Assert.That(Directory.GetFiles(_folder), Is.Empty);

            string path = Path.Combine(_folder, key + ".json");
            File.WriteAllText(path, "{broken");
            Assert.That(_library.SlotArt(key), Is.Null);
            _library.DeleteSlotArt("../" + key);
            Assert.That(File.Exists(path), Is.True);
        }

        [Test]
        public void CopyBindsToNewBodyAndSurvivesDeletionOfSource()
        {
            string key = Key(), copy = Key(), quick = "quick-" + key;
            var texture = new Texture2D(16, 9, TextureFormat.RGBA32, false);
            byte[] png;
            try { png = texture.EncodeToPNG(); }
            finally { UnityEngine.Object.DestroyImmediate(texture); }

            string path = Path.Combine(_folder, key + ".json");
            File.WriteAllText(path, JsonConvert.SerializeObject(new { _library.Scope, Key = key, Png = png }));
            File.Copy(path, Path.Combine(_folder, quick + ".json"));
            Assert.That(_library.SlotArt(quick), Is.Null);
            Assert.That(_library.SlotArt(key).texture.width, Is.EqualTo(16));
            _library.CopySlotArt(key, copy);
            _library.DeleteSlotArt(key);
            Assert.That(_library.SlotArt(key), Is.Null);
            Assert.That(_library.SlotArt(copy).texture.height, Is.EqualTo(9));
            _library.ReleaseSlotArt();
            Assert.That(_library.SlotArt(copy).texture.width, Is.EqualTo(16));
        }
    }
}
