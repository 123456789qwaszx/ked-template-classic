using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class MenuModalTests
    {
        private GameObject _canvas;

        [SetUp]
        public void SetUp()
        {
            _canvas = Object.Instantiate(Resources.Load<GameObject>("KedUI/KedUICanvas"));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_canvas);

        private T Panel<T>() where T : UIBase => _canvas.GetComponentInChildren<T>(true);

        private static Button FindButton(UIBase panel, string name) =>
            panel.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

        [Test]
        public void TemplateCanHideSaveAndSkipWhileKeepingLoad()
        {
            var menu = Panel<SystemMenuPanel>();
            menu.EnsureInitialized();
            menu.Present(new SystemMenuPanel.Model
            {
                ShowSave = false, ShowLoad = true, ShowSettings = false,
                ShowSkipEpisode = false, ShowTitle = false,
            });
            foreach (string hidden in new[] { "MenuSave", "MenuSkipEpisode", "MenuSettings", "MenuTitleReturn" })
                Assert.IsFalse(FindButton(menu, hidden).gameObject.activeSelf, hidden);
            Assert.IsTrue(FindButton(menu, "MenuLoad").gameObject.activeSelf);
            Assert.IsTrue(FindButton(menu, "MenuLoad").interactable);

            // 기존 모델로 다시 그리면 앞서 숨겼던 버튼도 원래 상태로 돌아온다.
            menu.Present(new SystemMenuPanel.Model { HasSaveSlots = true, CanSave = false, CanSkipEpisode = true });
            Assert.IsTrue(FindButton(menu, "MenuSave").gameObject.activeSelf);
            Assert.IsFalse(FindButton(menu, "MenuSave").interactable);
            Assert.IsTrue(FindButton(menu, "MenuSkipEpisode").gameObject.activeSelf);
            Assert.IsTrue(FindButton(menu, "MenuSkipEpisode").interactable);
        }

        [Test]
        public void RealPanelStackRestoresCoveredConfirmationAndAcceptsOnce()
        {
            var confirm = Panel<ConfirmPanel>();
            var notice = Panel<NoticePanel>();
            var layer = confirm.transform.parent;
            var ui = new UIManager(layer, layer, new UIResolver(new UIContext("Light", "ko-KR")),
                new UIPresentationApplier(), overlayLayer: layer);
            ui.Register(confirm);
            ui.Register(notice);
            var spec = ScriptableObject.CreateInstance<UIPresentationSpec>();
            try
            {
                using var controls = new ModalControls(ui, _ => spec);
                int calls = 0;
                controls.Confirm(ConfirmPanel.Question.Load, () => calls++, 2);
                controls.Notice(NoticePanel.Message.LoadFailed);
                var accept = FindButton(confirm, "ConfirmAccept");
                accept.onClick.Invoke();
                Assert.AreEqual(0, calls);
                Assert.AreSame(notice, ui.TopPanel);
                Assert.IsTrue(controls.TryCancel());
                Assert.AreSame(confirm, ui.TopPanel);
                accept.onClick.Invoke();
                accept.onClick.Invoke();
                Assert.AreEqual(1, calls);
                Assert.IsFalse(ui.HasPanel);
            }
            finally
            {
                Object.DestroyImmediate(spec);
            }
        }
    }
}
