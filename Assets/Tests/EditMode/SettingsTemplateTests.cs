using System;
using Ked.Samples.UI;
using Ked.Samples.UI.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ked.Classic.Tests
{
    // 기존 프리팹은 읽기만 하고 조합을 검사할 임시 패널만 만든다.
    public sealed class SettingsTemplateTests
    {
        [Test]
        public void SettingsPanelUsesOnlyTheSuppliedPages()
        {
            var kit = new KedUIKit(null);
            const string dir = "Assets/KedUI/Screens/Settings/Prefabs/";
            var text = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "TextSettingsPage.prefab");
            var display = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "DisplaySettingsPage.prefab");
            Assert.IsNotNull(text);
            Assert.IsNotNull(display);

            var root = SettingsSpec.Build(kit, new[] { text, display });
            try
            {
                var panel = root.GetComponent<SettingsPanel>();
                Assert.IsFalse(panel.IsTabVisible(SettingsPanel.Tab.Audio));
                Assert.IsTrue(panel.IsTabVisible(SettingsPanel.Tab.Text));
                Assert.IsFalse(panel.IsTabVisible(SettingsPanel.Tab.Playback));
                Assert.IsTrue(panel.IsTabVisible(SettingsPanel.Tab.Display));
                Assert.AreEqual(2, panel.PageRoot.childCount);
                Assert.IsTrue(panel.TryGetRect("SettingsTab_1", out var first));
                Assert.IsTrue(panel.TryGetRect("SettingsTab_3", out var second));
                Assert.AreEqual(83f, first.anchoredPosition.y - second.anchoredPosition.y, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AudioPageUsesTemplateVoiceIdsWithoutRecordCards()
        {
            var kit = new KedUIKit(null);
            var voices = new[] { ("guest", "손님", (Sprite)null), ("host", "주인", (Sprite)null) };
            var page = SettingsSpec.AudioPage(kit, voices);
            try
            {
                CollectionAssert.AreEqual(new[] { "guest", "host" }, page.GetComponent<AudioSettingsPage>().CharacterIds);
            }
            finally
            {
                Object.DestroyImmediate(page);
            }

            Assert.Throws<ArgumentException>(() => SettingsSpec.AudioPage(kit, new[] { voices[0], voices[0] }));
            Assert.Throws<ArgumentException>(() => SettingsSpec.Build(kit, Array.Empty<GameObject>()));
        }
    }
}
