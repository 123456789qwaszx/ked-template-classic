using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    // 게임을 실행하지 않고 실제 프리팹의 바인딩과 상태 전환을 확인한다.
    public sealed class ClassicReadingPanelTests
    {
        private GameObject _instance;

        private T Open<T>(string path) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/" + path + ".prefab");
            _instance = Object.Instantiate(prefab);
            return _instance.GetComponentsInChildren<T>(true).Single();
        }

        private T Element<T>(string name) where T : Component =>
            _instance.GetComponentsInChildren<T>(true).Single(c => c.name == name);

        private bool Shown(string name) => Element<RectTransform>(name).gameObject.activeSelf;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null) Object.DestroyImmediate(_instance);
        }

        [Test]
        public void ChoicesHideTheTrayButKeepTheMenu()
        {
            var screen = Open<PlayScreen>("Play/Prefabs/PlayScreen");
            screen.EnsureInitialized();
            screen.SetQuickFolded(false, true);
            screen.SetQuickAvailability(false, true, false);
            Assert.That(Shown("QuickBar"), Is.True);
            Assert.That(Element<Button>("Quick_save").interactable, Is.False);
            Assert.That(Element<Button>("Quick_rollback").interactable, Is.False);
            Assert.That(Element<Button>("Quick_skip").interactable, Is.True);
            screen.Options.SetVisibleImmediate(true);
            Assert.That(Shown("QuickBar") || Shown("QuickPin") || Shown("QuickFold"), Is.False);
            Assert.That(Shown("Quick_menu"), Is.True);
            screen.Options.SetVisibleImmediate(false);
            Assert.That(Shown("QuickBar"), Is.True);
        }

        [Test]
        public void MenuSeparatesHiddenActionsFromUnavailableActions()
        {
            var menu = Open<SystemMenuPanel>("Menu/Prefabs/SystemMenuPanel");
            menu.EnsureInitialized();
            var model = new SystemMenuPanel.Model { Chapter = "등대 방송실", ShowSave = true };
            menu.Present(model);
            Assert.That(Element<TMP_Text>("MenuChapter").text, Is.EqualTo(model.Chapter));
            Assert.That(Shown("MenuLoad"), Is.False);
            Assert.That(Shown("MenuSave"), Is.True);
            Assert.That(Element<Button>("MenuSave").interactable, Is.False);
            model.CanSave = model.ShowLoad = true;
            menu.Present(model);
            Assert.That(Shown("MenuLoad"), Is.True);
            Assert.That(Element<Button>("MenuSave").interactable, Is.True);
        }

        [Test]
        public void ReusedBacklogRowClearsVoiceAndCannotJumpToCurrentLine()
        {
            var row = Open<BacklogRow>("Backlog/Prefabs/BacklogPanel");
            row.EnsureInitialized();
            var voice = Element<CanvasGroup>("RowVoiceSlot");
            row.Present(new BacklogRow.Model { CanJump = true, HasVoice = true, Text = "이전" });
            Assert.That(Shown("RowJump"), Is.True);
            Assert.That(voice.blocksRaycasts, Is.True);
            row.Present(new BacklogRow.Model { CanJump = true, IsCurrent = true, Text = "현재" });
            Assert.That(Shown("RowJump"), Is.False);
            Assert.That(Shown("RowHighlight"), Is.True);
            Assert.That(voice.alpha, Is.Zero);
            Assert.That(voice.blocksRaycasts, Is.False);
            Assert.That(row.BodyText.text, Is.EqualTo("현재"));
        }
    }
}
