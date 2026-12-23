using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicSummerControlsTests
    {
        private GameObject _instance;

        private static GameObject Prefab(string name)
        {
            var path = $"Assets/Classic/UI/Common/Summer/Prefabs/{name}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            return prefab;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_instance);

        [TestCase("PrimaryButton")]
        [TestCase("SecondaryButton")]
        [TestCase("DangerButton")]
        [TestCase("TabButton")]
        public void ButtonKeepsFocusSeparateFromHoverAndSelection(string name)
        {
            _instance = Object.Instantiate(Prefab(name));
            var look = _instance.GetComponent<KedButton>();
            var image = _instance.GetComponent<Image>();
            var ring = _instance.transform.Find("FocusRing").gameObject;
            Assert.That(look.Button, Is.SameAs(_instance.GetComponent<Button>()));
            Assert.That(look.Label, Is.SameAs(_instance.transform.Find("Label").GetComponent<TMP_Text>()));
            CheckTypeface(look.Label);
            Assert.That(image.type, Is.EqualTo(Image.Type.Sliced));
            using var fields = new SerializedObject(look);
            void Check(string state, bool focused)
            {
                var sprite = fields.FindProperty(state).objectReferenceValue as Sprite;
                Assert.That(sprite, Is.Not.Null, state);
                Assert.That(image.sprite, Is.SameAs(sprite), state);
                Assert.That(ring.activeSelf, Is.EqualTo(focused), state);
            }

            Check("normalSprite", false);
            look.OnPointerEnter(null);
            Check("hoverSprite", false);
            look.OnSelect(null);
            Assert.That(ring.activeSelf, Is.True);
            look.OnPointerExit(null);
            look.SetSelectedLook(true);
            Check("selectedSprite", true);
            look.SetInteractable(false);
            Check("disabledSprite", false);
            Assert.That(look.Button.interactable, Is.False);
            Assert.That(_instance.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
        }

        [Test]
        public void LegacyTitleButtonStillUsesHoverRingAndDimmedDisabledLook()
        {
            var title = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Title/Prefabs/TitleScreen.prefab");
            var source = title.GetComponentsInChildren<KedButton>(true).Single(b => b.name == "NewGame");
            _instance = Object.Instantiate(source.gameObject);
            var look = _instance.GetComponent<KedButton>();
            var ring = _instance.transform.Find("NewGameFocus").gameObject;
            look.OnPointerEnter(null);
            Assert.That(ring.activeSelf, Is.True);
            look.SetInteractable(false);
            Assert.That(ring.activeSelf, Is.False);
            Assert.That(_instance.GetComponent<CanvasGroup>().alpha, Is.EqualTo(KedColors.DisabledAlpha));
        }

        private static void CheckTypeface(TMP_Text text)
        {
            Assert.That(text.font, Is.Not.Null);
            Assert.That(text.enableAutoSizing, Is.False, text.name);
        }

        [TestCase("TitleText", "")]
        [TestCase("BodyText", "")]
        [TestCase("CaptionText", "")]
        [TestCase("Panel", "Header/Title")]
        [TestCase("Dialogue", "Nameplate/Name")]
        [TestCase("Dialogue", "Body")]
        public void PreviewTextHasFont(string name, string path)
        {
            var root = Prefab(name).transform;
            var target = path.Length == 0 ? root : root.Find(path);
            Assert.That(target, Is.Not.Null, path);
            CheckTypeface(target.GetComponent<TMP_Text>());
        }

        [Test]
        public void SettingsControlsAreWiredAndApplyingAToggleDoesNotNotify()
        {
            var slider = Prefab("Slider").GetComponent<Slider>();
            Assert.That(slider.fillRect, Is.Not.Null);
            Assert.That(slider.handleRect, Is.Not.Null);
            _instance = Object.Instantiate(Prefab("Toggle"));
            var control = _instance.GetComponent<KedToggleSwitch>();
            Assert.That(control.Toggle, Is.SameAs(_instance.GetComponent<Toggle>()));
            control.Toggle.onValueChanged.AddListener(_ => Assert.Fail("설정 반영 중 값 변경 이벤트 발생"));
            var track = control.transform.Find("Track").GetComponent<Image>();
            var thumb = (RectTransform)track.transform.Find("Thumb");
            control.SetWithoutNotify(false);
            var off = track.sprite;
            float left = thumb.anchoredPosition.x;
            control.SetWithoutNotify(true);
            Assert.That(control.Toggle.isOn, Is.True);
            Assert.That(track.sprite, Is.Not.SameAs(off));
            Assert.That(thumb.anchoredPosition.x, Is.GreaterThan(left));
        }
    }
}
