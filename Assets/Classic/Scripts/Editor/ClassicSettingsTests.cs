using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    // 중첩 프리팹을 그대로 열어 탭과 각 조절부의 연결을 검사한다. PlayerPrefs와 실제 화면 모드는 건드리지 않는다.
    public sealed class ClassicSettingsTests
    {
        private GameObject _canvas;
        private SettingsPanel _panel;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Settings test", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1600, 900);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Settings/Prefabs/SettingsPanel.prefab");
            _panel = Object.Instantiate(prefab, _canvas.transform, false).GetComponent<SettingsPanel>();
            _panel.gameObject.SetActive(true);
            _panel.EnsureInitialized();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_canvas);

        private T Page<T>() where T : UIBase
        {
            var page = _panel.PageRoot.GetComponentsInChildren<T>(true).Single();
            page.gameObject.SetActive(true);
            page.EnsureInitialized();
            return page;
        }

        private T Part<T>(string name) where T : Component =>
            _panel.GetComponentsInChildren<T>(true).Single(item => item.name == name);

        [Test]
        public void FullPreviewRetainsTheControlsAndIndependentOpacity()
        {
            var page = Page<TextSettingsPage>();
            page.Present(new TextSettingsPage.Model
            {
                TextScale = 1, TypeSpeed = 20, BoxOpacity = .75f, NarrationShade = .4f
            }, null);
            var opacity = Part<Slider>("TextSlider_2");
            var stage = Part<RectTransform>("PreviewStage");
            Assert.That(opacity.value, Is.EqualTo(75));
            Assert.That(stage.lossyScale.x, Is.EqualTo(.45f).Within(.001f));
            page.Expand(true);
            Assert.That(stage.lossyScale.x, Is.EqualTo(1f).Within(.001f));
            Part<Button>("NarrationMode").onClick.Invoke();
            Assert.That(opacity.value, Is.EqualTo(40));
            Part<Button>("TextSlider_2Plus").onClick.Invoke();
            Assert.That(opacity.value, Is.EqualTo(41));
            Part<Button>("DialogueMode").onClick.Invoke();
            Assert.That(opacity.value, Is.EqualTo(75));
            page.Expand(false);
            Assert.That(stage.parent.name, Is.EqualTo("MiniSlot"));
            Assert.That(Part<Slider>("TextSlider_2"), Is.SameAs(opacity));
            Part<Toggle>("InstantToggle").isOn = true;
            Assert.That(Part<Slider>("TextSlider_1").interactable, Is.False);
        }

        [Test]
        public void UnvoicedAudioKeepsMusicAndEffectsAndCanRestoreVoiceOptions()
        {
            var page = Page<AudioSettingsPage>();
            page.Present(new AudioSettingsPage.Model { Master = 1f, Bgm = .8f, Sfx = .8f, Voice = .8f });
            page.ShowChannels(false, false, false);
            Assert.That(Part<RectTransform>("VoiceRow").gameObject.activeSelf, Is.False);
            Assert.That(Part<Slider>("AudioSlider_1").value, Is.EqualTo(80));
            Assert.That(Part<Slider>("AudioSlider_2").value, Is.EqualTo(80));
            page.ShowChannels(false, true, true);
            Assert.That(page.VoiceOptions.gameObject.activeSelf, Is.True);
            Assert.That(Part<RectTransform>("VoiceRow").gameObject.activeSelf, Is.True);
        }

        [Test]
        public void SwitchingToControlsDoesNotRequestAResolutionChange()
        {
            Assert.That(_panel.IsTabVisible(SettingsPanel.Tab.Controls), Is.True);
            var page = Page<DisplaySettingsPage>();
            int requests = 0;
            page.DisplayRequested += (_, _, _) => requests++;
            page.Present(new DisplaySettingsPage.Model { Fullscreen = Screen.fullScreen });
            page.PreviewFullscreen();
            page.ShowControls(true);
            Assert.That(Part<RectTransform>("ControlsRoot").gameObject.activeSelf, Is.True);
            Assert.That(Part<RectTransform>("DisplayRoot").gameObject.activeSelf, Is.False);
            Assert.That(requests, Is.Zero);
        }
    }
}
