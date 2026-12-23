using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicEndPanelTests
    {
        private EpisodeEndPanel _end;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/EpisodeEnd/Prefabs/EpisodeEndPanel.prefab");
            _end = Object.Instantiate(prefab).GetComponent<EpisodeEndPanel>();
            _end.gameObject.SetActive(true);
            _end.EnsureInitialized();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_end.gameObject);

        private T Find<T>(string name) where T : Component =>
            _end.GetComponentsInChildren<T>(true).Single(c => c.name == name);

        [Test]
        public void NextRetryAndTitleNeverExposeAnInactiveAction()
        {
            var model = new EpisodeEndPanel.Model { Title = "One", ActionLabel = "Next", ReturnLabel = "Title" };
            _end.Present(model);
            Assert.IsTrue(Find<Button>("NextChapter").gameObject.activeInHierarchy);
            Assert.IsTrue(Find<Button>("EndTitleReturn").gameObject.activeInHierarchy);
            Assert.IsFalse(Find<Button>("EndOnly").gameObject.activeInHierarchy);
            model.ActionLabel = "Retry";
            _end.Present(model);
            Assert.AreEqual("Retry", Find<TMP_Text>("NextChapterLabel").text);
            model.ActionLabel = null;
            _end.Present(model);
            Assert.IsFalse(Find<Button>("NextChapter").gameObject.activeInHierarchy);
            Assert.IsFalse(Find<Button>("EndTitleReturn").gameObject.activeInHierarchy);
            Assert.IsTrue(Find<Button>("EndOnly").gameObject.activeInHierarchy);
        }

        [Test]
        public void ShortPageClearsPriorRowsAndReopenRestoresTheChapter()
        {
            var data = new EndingCredits
            {
                Credits = Enumerable.Range(1, 4).Select(n =>
                    new EndingCredits.Entry { Role = "Role", Name = n.ToString() }).ToArray()
            };
            _end.Roll(data, null, null, "Sample", null, true);
            Assert.IsNotNull(_end.GetComponent<AudioSource>().outputAudioMixerGroup);
            Assert.IsFalse(Find<Image>("EndPicture").enabled);
            Assert.AreEqual("Sample", Find<TMP_Text>("WorkTitle").text);
            _end.TickCredits(2);
            Assert.AreEqual("3", Find<TMP_Text>("Name2").text);
            _end.SetPaused(true);
            _end.TickCredits(100);
            Assert.AreEqual("3", Find<TMP_Text>("Name2").text);
            _end.SetPaused(false);
            _end.TickCredits(6);
            Assert.AreEqual("4", Find<TMP_Text>("Name0").text);
            Assert.AreEqual("", Find<TMP_Text>("Name2").text);
            _end.TickCredits(6);
            Assert.IsTrue(Find<TMP_Text>("Thanks").gameObject.activeInHierarchy);
            Assert.IsFalse(Find<TMP_Text>("Name0").gameObject.activeInHierarchy);
            _end.Present(new EpisodeEndPanel.Model { Title = "Chapter", ReturnLabel = "Title" });
            Assert.IsFalse(_end.ShowingCredits);
            Assert.IsTrue(Find<TMP_Text>("EndTitle").gameObject.activeInHierarchy);
            Assert.IsFalse(Find<Button>("Pause").gameObject.activeInHierarchy);
        }
    }
}
