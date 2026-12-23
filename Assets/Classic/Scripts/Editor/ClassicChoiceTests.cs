using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicChoiceTests
    {
        private Scene _scene;
        private GameObject _canvas;
        private PlayOptionsBox _box;
        private CustomOptionItem _template;

        [SetUp]
        public void SetUp()
        {
            // 열린 씬과 분리해 실제 항목 원본과 재생 프리팹의 목록만 사용한다.
            _scene = EditorSceneManager.OpenPreviewScene("Assets/Classic/Scenes/Classic.unity");
            _template = _scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<KedUIHost>(true)).Single().OptionItemPrefab;
            Assert.That(_template.gameObject.activeSelf, Is.False);

            _canvas = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1600, 900);
            var screen = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Play/Prefabs/PlayScreen.prefab");
            var source = (RectTransform)screen.transform.Find("SafeAreaRoot/HudRoot/OptionsRoot");
            var root = Object.Instantiate(source, _canvas.transform, false);
            var scroll = root.GetComponentInChildren<ScrollRect>(true);
            Assert.That(scroll.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
            _box = new PlayOptionsBox(root, root.GetComponent<CanvasGroup>(), scroll.content);
        }

        [TearDown]
        public void TearDown()
        {
            if (_canvas != null) Object.DestroyImmediate(_canvas);
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
        }

        private CustomOptionItem Add(string label, bool available = true, string effect = "")
        {
            var item = Object.Instantiate(_template, _box.ItemContainer, false);
            item.gameObject.SetActive(true);
            item.Bind(label, available, effect, _box.ItemContainer.childCount);
            return item;
        }

        [Test]
        public void NumberFocusAndLockFollowTheRealItem()
        {
            var first = Add("아직 안 썼다고 말한다");
            var locked = Add("다이얼을 돌린다  (신뢰도 부족)", false);
            int changes = 0;
            _box.VisibilityChanged += _ => changes++;
            _box.SetShown(true);
            _box.SetShown(true);
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(first.transform.Find("ChoiceNumber").GetComponent<TMP_Text>().text, Is.EqualTo("01"));
            Assert.That(first.transform.Find("EffectText").gameObject.activeSelf, Is.False);
            first.OnSelect(new BaseEventData(EventSystem.current));
            Assert.That(first.image.overrideSprite, Is.SameAs(first.spriteState.selectedSprite));
            Assert.That(first.transform.Find("SelectionIndicator").gameObject.activeSelf, Is.True);
            Assert.That(locked.image.overrideSprite, Is.SameAs(locked.spriteState.disabledSprite));
            Assert.That(locked.transform.Find("ChoiceArrow").GetComponent<Image>().sprite.name, Is.EqualTo("lock"));

            int submitted = 0;
            first.Submitted += _ => submitted++;
            locked.Submitted += _ => Assert.Fail("잠긴 항목을 선택했습니다.");
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            locked.OnPointerClick(click);
            first.OnPointerClick(click);
            first.OnPointerClick(click);
            Assert.That(submitted, Is.EqualTo(1));
            _box.SetShown(false);
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void WrappedChoiceAndItsEffectStayWithinTheScrollAreaOnFocus()
        {
            var first = Add("대답한다");
            for (int i = 0; i < 4; i++) Add("잠시 기다린다");
            var last = Add("아직 원고는 쓰지 못했다고 사실대로 말하고 서하에게 방송을 도와 달라고 부탁한다",
                effect: "신뢰도 +1");
            _box.SetShown(true);
            var scroll = _box.ItemContainer.GetComponentInParent<ScrollRect>();
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(((RectTransform)last.transform).rect.height, Is.GreaterThan(((RectTransform)first.transform).rect.height));
            last.OnSelect(new BaseEventData(EventSystem.current));
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, last.transform);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin - 1f));
            Assert.That(bounds.max.y, Is.LessThanOrEqualTo(scroll.viewport.rect.yMax + 1f));
            var label = RectTransformUtility.CalculateRelativeRectTransformBounds(last.transform, last.transform.Find("Label"));
            var effect = RectTransformUtility.CalculateRelativeRectTransformBounds(last.transform, last.transform.Find("EffectText"));
            Assert.That(label.min.y, Is.GreaterThan(effect.max.y));
        }
    }
}
