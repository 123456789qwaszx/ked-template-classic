using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicGalleryTests
    {
        private ExtraPanel _panel;
        private AlbumPage _page;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Extra/Prefabs/ExtraPanel.prefab");
            _panel = Object.Instantiate(prefab).GetComponent<ExtraPanel>();
            _panel.gameObject.SetActive(true);
            _panel.EnsureInitialized();
            _panel.Present(null, null, "Sample", true, k => k == ArchiveKind.Scenes || k == ArchiveKind.Album);
            _page = _panel.GetComponentInChildren<AlbumPage>(true);
            _page.EnsureInitialized();
            _page.ResolvePicture = _ => null;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_panel.gameObject);

        private T Find<T>(string name) where T : Component =>
            _panel.GetComponentsInChildren<T>(true).Single(c => c.name == name);

        private void Page(ArchiveEntry[] items, bool favorites = false)
        {
            _panel.Show(ArchiveKind.Scenes, false);
            _page.gameObject.SetActive(true);
            _page.Present(ArchiveKind.Scenes, items, 0, 0, 1, "", favorites, true, _ => false, _ => false, null);
        }

        [Test]
        public void HubAndTabsOfferTheSameSectionsAndUseTheAuthoredPageRoot()
        {
            Assert.That(_page.HasCards(), Is.True);
            Assert.That(_page.transform.parent, Is.EqualTo(_panel.PageRoot));
            Assert.That(_panel.GetComponentInChildren<CGPage>(true).transform.parent, Is.EqualTo(_panel.PageRoot));
            _panel.Show(ArchiveKind.Scenes, true);
            Assert.That(Find<Button>("HubScenes").gameObject.activeInHierarchy, Is.True);
            Assert.That(Find<Button>("HubMusic").gameObject.activeSelf, Is.False);
            Assert.That(Find<TMP_Text>("WorkFallback").text, Is.EqualTo("Sample"));
            _panel.Show(ArchiveKind.Scenes, false);
            Assert.That(Find<Button>("TabMusic").gameObject.activeSelf, Is.False);
            Assert.That(Find<KedButton>("TabScenes").IsSelectedLook, Is.True);
            Assert.That(Find<Button>("HubScenes").gameObject.activeInHierarchy, Is.False);
        }

        [Test]
        public void ChangingFilterDoesNotKeepFavoriteHandlersOrRevealLockedItems()
        {
            var first = new ArchiveEntry { Kind = ArchiveKind.Scenes, Id = "1", Title = "Hello", Unlocked = true };
            var secret = new ArchiveEntry { Kind = ArchiveKind.Scenes, Id = "2", Title = "Secret", Subtitle = "Spoiler" };
            int likes = 0;
            _page.Like += _ => likes++;
            Page(new[] { first, secret });
            Page(new[] { first, secret });
            var card = Find<GalleryView>("Wide1");
            card.transform.Find("Heart").GetComponent<Button>().onClick.Invoke();
            Assert.That(likes, Is.EqualTo(1));
            var locked = Find<GalleryView>("Wide2");
            Assert.That(locked.Button.interactable, Is.False);
            Assert.That(locked.GetComponentsInChildren<TMP_Text>(true).Any(t =>
                t.text == "Secret" || t.text == "Spoiler"), Is.False);
            Page(new[] { first, secret, secret, secret });
            Assert.That(card.gameObject.activeInHierarchy, Is.False);
            Assert.That(Find<GalleryView>("Stories1").gameObject.activeInHierarchy, Is.True);
            Page(System.Array.Empty<ArchiveEntry>(), true);
            Assert.That(Find<TMP_Text>("Empty").gameObject.activeInHierarchy, Is.True);
            Assert.That(Find<Button>("All").interactable, Is.True);
        }
    }
}
