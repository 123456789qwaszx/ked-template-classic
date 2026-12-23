using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicArchiveViewerTests
    {
        private GameObject _instance;

        private T Spawn<T>() where T : ClassicDialog
        {
            string name = typeof(T).Name;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Classic/UI/Overlays/{name}/{name}.prefab");
            _instance = Object.Instantiate(prefab);
            return _instance.GetComponent<T>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_instance);

        private T Find<T>(string name) where T : Component =>
            _instance.GetComponentsInChildren<T>(true).Single(item => item.name == name);

        [Test]
        public void ViewerSkipsLockedItemsAndKeepsMissingImagesNavigable()
        {
            var dialog = Spawn<ArtworkDialog>();
            var first = new ArchiveEntry { Title = "A", Unlocked = true };
            var last = new ArchiveEntry { Title = "B", Unlocked = true };
            ArchiveEntry visited = null;
            dialog.Present(new[] { first, new ArchiveEntry(), last }, 0, true, item => visited = item, () => { });
            Assert.That(visited, Is.SameAs(first));
            Assert.That(Find<Image>("Art").preserveAspect, Is.True);
            Assert.That(Find<Image>("Art").enabled, Is.False);
            Assert.That(Find<Button>("Previous").interactable, Is.False);
            Find<Button>("Next").onClick.Invoke();
            Assert.That(visited, Is.SameAs(last));
            Assert.That(Find<TMP_Text>("Title").text, Is.EqualTo("B"));
            Assert.That(Find<Button>("Next").interactable, Is.False);
            Find<Button>("Previous").onClick.Invoke();
            Assert.That(visited, Is.SameAs(first));
            Find<Button>("Hide").onClick.Invoke();
            Assert.That(Find<RectTransform>("Controls").gameObject.activeSelf, Is.False);
        }

        [Test]
        public void ReplayUsesTheAuthoredSpeakerAndReturnsOnlyAfterTheLastPage()
        {
            var dialog = Spawn<EpilogueDialog>();
            var entry = new ArchiveEntry
            {
                Unlocked = true, Kind = ArchiveKind.Scenes,
                Speakers = new[] { "Pilot", "" },
                Pages = new[] { "Pilot: Ready.", "Silence." }
            };
            int returns = 0;
            dialog.Present(entry, false, () => returns++);
            var text = Find<TMP_Text>("Body");
            Assert.That(Find<ScrollRect>("Scroll").content, Is.SameAs(text.rectTransform));
            Assert.That(text.richText, Is.False);
            Assert.That(text.text, Is.EqualTo("Ready."));
            Assert.That(Find<TMP_Text>("Speaker").text, Is.EqualTo("Pilot"));
            Find<Button>("Next").onClick.Invoke();
            Assert.That(text.text, Is.EqualTo("Silence."));
            Assert.That(Find<TMP_Text>("Speaker").gameObject.activeInHierarchy, Is.False);
            Assert.That(returns, Is.Zero);
            Find<Button>("Next").onClick.Invoke();
            Assert.That(returns, Is.EqualTo(1));
        }

        [Test]
        public void ReaderRejectsALockedStoryEvenIfPageDataExists()
        {
            var dialog = Spawn<EpilogueDialog>();
            int returns = 0;
            dialog.Present(new ArchiveEntry { Pages = new[] { "spoiler" } }, true, () => returns++);
            Assert.That(returns, Is.EqualTo(1));
            Assert.That(Find<TMP_Text>("Body").text, Is.Not.EqualTo("spoiler"));
        }
    }
}
