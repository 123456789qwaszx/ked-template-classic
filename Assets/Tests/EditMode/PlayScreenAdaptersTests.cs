using System;
using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ked.Classic.Tests
{
    // 게임을 시작하거나 저장 파일을 열지 않고 실제 캔버스의 직렬화 참조로 검사한다.
    public sealed class PlayScreenAdaptersTests
    {
        private sealed class TestView : IPresentationView
        {
            public void GoToPresentationView() { }
        }

        private GameObject _canvas;
        private PlayScreen _screen;
        private CustomOptionItem _option;
        private DialogueSurfaceLayoutPresetDBSO _layouts;

        [SetUp]
        public void SetUp()
        {
            var prefab = Resources.Load<GameObject>("KedUI/KedUICanvas");
            Assert.IsNotNull(prefab);
            _canvas = Object.Instantiate(prefab);
            _screen = _canvas.GetComponentInChildren<PlayScreen>(true);
            Assert.IsNotNull(_screen);

            // KedUIHost는 템플릿의 기본 어셈블리에 있으므로 Unity의 직렬화 필드로 읽는다.
            var host = _canvas.GetComponents<MonoBehaviour>()
                .Single(c => c != null && c.GetType().Name == "KedUIHost");
            using var data = new SerializedObject(host);
            _option = data.FindProperty("optionItemPrefab").objectReferenceValue as CustomOptionItem;
            _layouts = data.FindProperty("surfaceLayoutDb").objectReferenceValue as DialogueSurfaceLayoutPresetDBSO;
            Assert.IsNotNull(_option);
            Assert.IsNotNull(_layouts);
        }

        [TearDown]
        public void TearDown()
        {
            if (_canvas != null)
                Object.DestroyImmediate(_canvas);
        }

        [Test]
        public void CommonControlsHandleClassicHudButtonsOnceAndDetachOnClose()
        {
            // 실제 캔버스의 버튼만 검사한다. 무대와 시나리오는 실행하지 않는다.
            var layer = _canvas.transform;
            var ui = new UIManager(layer, layer, null, null, overlayLayer: layer);
            ui.Register(_screen);
            var poller = _canvas.AddComponent<AdvanceInputPoller>();
            var runtime = new PresentationRuntime(null, null, null, null, null, null, poller);
            var buttons = _screen.GetComponentsInChildren<Button>(true);
            void Click(PlayScreen.Refs key) => buttons.Single(b => b.name == key.ToString()).onClick.Invoke();
            var bar = _screen.GetComponentsInChildren<RectTransform>(true)
                .Single(t => t.name == nameof(PlayScreen.Refs.QuickBar));

            using (var controls = new PlayScreenControls(ui, runtime, new PlaybackRuntimeState(), poller, new[] { 2f, 4f, 8f }))
            {
                controls.Present(true);
                controls.Present(false);
                Click(PlayScreen.Refs.QuickFold);
                Assert.IsFalse(bar.gameObject.activeSelf);
                Click(PlayScreen.Refs.QuickFold);
                Assert.IsTrue(bar.gameObject.activeSelf);
                Click(PlayScreen.Refs.Quick_hide_ui);
                Assert.IsTrue(_screen.IsHudHidden);
                controls.Present(false);
                Assert.IsTrue(_screen.IsHudHidden);
                Click(PlayScreen.Refs.RestoreArea);
                Assert.IsFalse(_screen.IsHudHidden);
                Assert.IsNotNull(poller.InputBlocked);
            }

            Click(PlayScreen.Refs.Quick_hide_ui);
            Assert.IsFalse(_screen.IsHudHidden);
            Assert.IsNull(poller.InputBlocked);
        }

        [Test]
        public void BindsClassicDialogueAndStackToTheirOwnTextTargets()
        {
            var adapters = new PlayScreenAdapters(_screen, _option);
            var bindings = new PresentationBindings();
            var view = new TestView();
            adapters.Bind(bindings, view, _layouts);

            Assert.AreSame(view, bindings.View);
            Assert.AreSame(_layouts, bindings.Layouts);
            Assert.AreSame(_screen.Dialogue.Line, bindings.DialogueBox.GetLineText());
            Assert.AreSame(_screen.Stack.Line, bindings.Stack.GetLineText());
            Assert.IsNotNull(Resources.Load<Shader>("KedUI/PortraitCapture"));

            bindings.DialogueBox.PrimeText("대사", "여행자", true);
            bindings.Stack.Render(new[] { "이전 줄" }, "현재 줄");
            Assert.AreEqual("대사", bindings.DialogueBox.GetLineText().text);
            Assert.AreEqual("현재 줄", bindings.Stack.GetLineText().text);
            Assert.AreEqual(0, bindings.Stack.GetLineText().maxVisibleCharacters);
        }

        [Test]
        public void BindsMessengerAndKeepsTheGamesImageResolver()
        {
            Func<string, Sprite> resolve = _ => null;
            _screen.Messenger.AvatarResolver = resolve;
            var adapters = new PlayScreenAdapters(_screen, _option);
            var bindings = new PresentationBindings();
            adapters.Bind(bindings, new TestView(), _layouts);

            Assert.AreSame(resolve, _screen.Messenger.AvatarResolver);
            Assert.IsNotNull(_screen.Messenger.PictureResolver);
            bindings.Messenger.Render(new MessengerHeader("약속", "접속", "", MessengerBackdrop.Keep, 0f),
                Array.Empty<MessengerEntry>(), false);
            var title = _screen.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "MessengerTitle");
            Assert.AreEqual("약속", title.text);
        }

        [Test]
        public void UsesTheCanvasOptionPrefabAndSubmitsOnlyOnce()
        {
            var adapters = new PlayScreenAdapters(_screen, _option);
            Assert.IsInstanceOf<ChapterOptionsView>(adapters.Options);
            Assert.AreSame(_screen.Options.ItemContainer, adapters.OptionsBox.ItemContainer);

            adapters.OptionsBox.SetVisibleImmediate(true);
            adapters.OptionsBox.SetInputEnabled(true);
            var item = Object.Instantiate(_option, adapters.OptionsBox.ItemContainer);
            item.gameObject.SetActive(true);
            int submitted = 0;
            item.Submitted += _ => submitted++;
            item.Bind("잠김", false);
            item.OnSubmit(null);
            Assert.AreEqual(0, submitted);
            item.Bind("선택", true);
            item.OnSubmit(null);
            item.OnSubmit(null);
            Assert.AreEqual(1, submitted);
        }
    }
}
