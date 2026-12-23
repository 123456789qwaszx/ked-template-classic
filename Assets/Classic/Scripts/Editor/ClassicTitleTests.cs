using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicTitleTests
    {
        private GameObject _canvas;
        private TitleScreen _title;

        [SetUp]
        public void OpenPrefab()
        {
            _canvas = new GameObject("Title test", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1600, 900);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Title/Prefabs/TitleScreen.prefab");
            _title = Object.Instantiate(prefab, _canvas.transform, false).GetComponent<TitleScreen>();
            _title.gameObject.SetActive(true);
            _title.EnsureInitialized();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_canvas);

        private T Part<T>(string name) where T : Component =>
            _title.GetComponentsInChildren<T>(true).Single(item => item.name == name);

        private string[] Menu() => Part<VerticalLayoutGroup>("MenuColumn")
            .GetComponentsInChildren<Button>().Select(item => item.name).ToArray();

        [Test]
        public void FirstVisitAndResumeKeepTheMenuCentered()
        {
            var model = new TitleScreen.Model { ShowExtra = true, ShowLoad = true };
            _title.Present(model);
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.NewGame));
            CollectionAssert.AreEqual(new[] { "NewGame", "Load", "OpenExtra", "OpenSettings", "Quit" }, Menu());
            var menu = Part<RectTransform>("MenuColumn");
            LayoutRebuilder.ForceRebuildLayoutImmediate(menu);
            float y = Part<RectTransform>("NewGame").anchoredPosition.y;
            model.CanContinue = true;
            _title.Present(model);
            LayoutRebuilder.ForceRebuildLayoutImmediate(menu);
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.Continue));
            Assert.That(Menu().First(), Is.EqualTo("Continue"));
            Assert.That(Part<RectTransform>("NewGame").anchoredPosition.y, Is.EqualTo(y - 46).Within(.1f));
            Assert.That(Part<RectTransform>("StatusBand").gameObject.activeSelf, Is.False);
        }

        [Test]
        public void RecoveryTakesOneRowAndUsesTheCurrentActionOnce()
        {
            int calls = 0;
            _title.Present(new TitleScreen.Model { Recover = () => calls += 10 });
            var model = new TitleScreen.Model { Recover = () => calls++, Status = "기록 복구" };
            _title.Present(model);
            CollectionAssert.AreEqual(new[] { "Recovery", "NewGame", "OpenSettings", "Quit" }, Menu());
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.Recovery));
            Assert.That(Part<TMP_Text>("Status").gameObject.activeInHierarchy, Is.True);
            Part<Button>("Recovery").onClick.Invoke();
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void PreferredActionMustExistAndResumeHasPriority()
        {
            var model = new TitleScreen.Model { PreferExtra = true };
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.NewGame));
            model.ShowExtra = true;
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.OpenExtra));
            model.PreferLoad = true;
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.OpenExtra));
            model.ShowLoad = true;
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.Load));
            model.CanContinue = true;
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.Continue));
            model.Recover = () => { };
            Assert.That(model.FirstChoice, Is.EqualTo(TitleScreen.Refs.Recovery));
            _title.Present(model);
            CollectionAssert.DoesNotContain(Menu(), "Continue");
            CollectionAssert.Contains(Menu(), "Recovery");
        }

        [Test]
        public void ArtAndMusicCanBeReplacedWithoutOpeningAStory()
        {
            var art = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Classic/UI/Common/Summer/Sprites/menu_active.png");
            Assert.That(art, Is.Not.Null);
            int requests = 0;
            _title.Present(new TitleScreen.Model
            {
                WorkTitle = "새 작품", Cover = art, Logo = art,
                LoadMusic = () => { requests++; return null; }
            });
            Assert.That(requests, Is.Zero);
            Assert.That(Part<RectTransform>("TitleFallback").gameObject.activeSelf, Is.False);
            Assert.That(Part<Image>("Logo").preserveAspect, Is.True);
            Assert.That(Part<Image>("Cover").sprite, Is.SameAs(art));
            Assert.That(Part<Button>("TitleMusicButton").gameObject.activeSelf, Is.True);
            _title.SetAssets(null, null, null);
            Assert.That(Part<Image>("Cover").sprite, Is.Null);
            Assert.That(Part<Image>("Overhang").gameObject.activeSelf, Is.False);
            Assert.That(Part<TMP_Text>("Brand").text, Is.EqualTo("새 작품"));
            Assert.That(Part<TMP_Text>("Brand").gameObject.activeInHierarchy, Is.True);
            Assert.That(Part<Button>("TitleMusicButton").gameObject.activeSelf, Is.False);
        }

        [Test]
        public void HighlightExtendsTheSelectedFaceOnly()
        {
            var item = Part<TitleMenuItem>("NewGame");
            var look = item.GetComponent<KedButton>();
            var focus = Part<RectTransform>("NewGameFocus");
            var rest = Part<RectTransform>("NewGameRest");
            item.OnSelect(null);
            Assert.That(look.IsSelectedLook, Is.True);
            Assert.That(focus.gameObject.activeSelf, Is.True);
            Assert.That(focus.rect.width, Is.GreaterThan(rest.rect.width));
            Assert.That(rest.gameObject.activeSelf, Is.False);
            item.OnDeselect(null);
            Assert.That(rest.gameObject.activeSelf, Is.True);
            Assert.That(focus.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void PreviousRunBelongsToTheLoadPage()
        {
            var load = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Record/Prefabs/LoadPage.prefab").GetComponent<LoadPage>();
            Assert.That(load.PreviousRun, Is.Not.Null);
            Assert.That(load.PreviousRun, Is.Not.SameAs(load.ManageSlots));
            Assert.That(load.PreviousRun.gameObject.activeSelf, Is.False);
        }
    }
}
