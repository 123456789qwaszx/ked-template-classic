using System;
using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ked.Classic.Tests
{
    // 실제 Classic 글꼴과 TMP의 줄바꿈을 사용한다. 페이지 수나 글자 수를 고정하지 않는다.
    public sealed class ClassicReadingTests
    {
        private RectTransform _root;
        private TMP_Text _line;
        private TMP_Text _before;
        private GameObject _more, _next;
        private PlayStackPanel _stack;
        private const float StackFontSize = 34f;
        private static readonly string LongText = string.Concat(Enumerable.Repeat(
            "천막 앞에서 기다리던 다인은 언덕 너머의 시장을 바라보았다. ", 55));

        [SetUp]
        public void SetUp()
        {
            // TMP는 Canvas가 없으면 ForceMeshUpdate에서도 페이지를 계산하지 않는다.
            _root = new GameObject("Reading", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup))
                .GetComponent<RectTransform>();
            _root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _root.sizeDelta = new Vector2(1600, 900);
            _before = Body("StackPrevious");
            _line = Body("StackLine");
            _line.fontSize = StackFontSize;
            _more = Child("StackMore").gameObject;
            _next = Child("StackNext").gameObject;
            _stack = new PlayStackPanel(_root, _root.GetComponent<CanvasGroup>(), _before, _line);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root.gameObject);

        [TestCase("bottom")]
        [TestCase("speaker_bottom")]
        public void BoxedPresetKeepsTheAuthoredReadingLayout(string key)
        {
            var db = AssetDatabase.LoadAssetAtPath<DialogueSurfaceLayoutPresetDBSO>(
                "Assets/Classic/Settings/KedSurfaceLayoutPresetDB.asset");
            Assert.That(db.Contains(key), Is.True);
            var preset = db.FindOrDefault(key);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Play/Prefabs/PlayScreen.prefab");
            var frame = prefab.transform.Find("SafeAreaRoot/HudRoot/DialogueFrame");
            var box = (RectTransform)frame.Find("DialogueBox");
            var viewport = (RectTransform)frame.Find("DialogueTextViewport");
            var speaker = (RectTransform)frame.Find("Speaker");
            Assert.That(viewport.anchorMin, Is.EqualTo(preset.lineAnchorMin));
            Assert.That(viewport.anchorMax, Is.EqualTo(preset.lineAnchorMax));
            Assert.That(viewport.pivot, Is.EqualTo(preset.linePivot));
            Assert.That(viewport.anchoredPosition, Is.EqualTo(preset.lineAnchoredPosition));
            Assert.That(viewport.sizeDelta, Is.EqualTo(preset.lineSizeDelta));
            Assert.That(viewport.GetComponentInChildren<TMP_Text>(true).fontSize, Is.EqualTo(preset.lineFontSize));
            Assert.That(speaker.anchoredPosition, Is.EqualTo(preset.nameAnchoredPosition));
            Assert.That(speaker.sizeDelta, Is.EqualTo(preset.nameSizeDelta));
            Assert.That(speaker.GetComponent<TMP_Text>().fontSize, Is.EqualTo(preset.nameFontSize));
            Assert.That(viewport.offsetMin.x, Is.GreaterThan(box.offsetMin.x));
            Assert.That(viewport.offsetMax.x, Is.LessThan(box.offsetMax.x));
            Assert.That(viewport.offsetMin.y, Is.GreaterThan(box.offsetMin.y));
            Assert.That(viewport.offsetMax.y, Is.LessThan(box.offsetMax.y));
        }

        [Test]
        public void StackMarkersFollowTheTextAndReturnOnPageBreak()
        {
            const string current = "파도 소리가 들렸다.";
            var marker = (RectTransform)_next.transform;
            _stack.Render(Array.Empty<string>(), current);
            _stack.SetShown(true);
            float initial = marker.anchoredPosition.y;
            var history = new[] { "마이크를 켰다." };
            _stack.Render(history, current);
            Assert.That(marker.anchoredPosition.y, Is.LessThan(initial));
            Assert.That(((RectTransform)_more.transform).anchoredPosition.y,
                Is.EqualTo(marker.anchoredPosition.y));
            _stack.ObserveLine(new[] { "stack", "nvlpage" });
            _stack.Render(history, current);
            Assert.That(marker.anchoredPosition.y, Is.EqualTo(initial).Within(.01f));
        }

        private RectTransform Child(string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(_root, false);
            return rect;
        }

        private TMP_Text Body(string name)
        {
            var rect = Child(name);
            rect.anchorMin = new Vector2(.16f, .10f);
            rect.anchorMax = new Vector2(.84f, .83f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/Classic/UI/Fonts/NotoSansKR-Medium SDF.asset");
            Assert.That(text.font, Is.Not.Null);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        [TestCase(.8f)]
        [TestCase(1f)]
        [TestCase(1.3f)]
        [TestCase(60f * 1.3f / 27f)] // 프로젝트의 최대 크기와 사용자 확대를 함께 적용한다.
        public void LongAdvWaitsBeforeFirstCharacterOnEachPage(float scale)
        {
            var viewport = Child("DialogueTextViewport");
            viewport.sizeDelta = new Vector2(1230, 106);
            var line = Body("DialogueText");
            line.rectTransform.SetParent(viewport, false);
            var pages = Child("Input").gameObject.AddComponent<PlayLineScroll>();
            pages.Bind(viewport, line, null, _more.GetComponent<RectTransform>(), null, _next);
            pages.SetShown(true);
            line.text = LongText;
            line.maxVisibleCharacters = 0;
            pages.Fit(27f * scale, 0);
            Assert.That(line.fontSize, Is.EqualTo(27f * scale).Within(.01f));
            Assert.That(pages.PageCount, Is.GreaterThan(1));
            Assert.That(pages.Turn(1), Is.False);
            int count = line.textInfo.characterCount;
            Assert.That(count, Is.EqualTo(LongText.Length));
            int waits = 0;
            for (int i = 0; i < count; ++i)
            {
                if (pages.WaitBefore(i))
                {
                    Assert.That(_more.activeSelf && !_next.activeSelf);
                    Assert.That(pages.Turn(1));
                    Assert.That(pages.FirstCharacter, Is.EqualTo(i));
                    Assert.That(pages.WaitBefore(i), Is.False);
                    pages.ClearWait();
                    waits++;
                }
                line.maxVisibleCharacters = i + 1;
            }
            Assert.That(waits, Is.EqualTo(pages.PageCount - 1));
            pages.SetCompleted(true);
            Assert.That(!_more.activeSelf && _next.activeSelf);
            Assert.That(pages.Turn(1), Is.False);
            Assert.That(pages.Turn(-1));
            Assert.That(_more.activeSelf && !_next.activeSelf);
            Assert.That(line.text, Is.EqualTo(LongText));
        }

        [Test]
        public void ReplacingDisplayedTextRepaginatesOnlyWhenBodyChanges()
        {
            var viewport = Child("Viewport");
            var input = Child("Input");
            var line = Body("DialogueText");
            line.rectTransform.SetParent(viewport, false);
            var box = new PlayDialogueBox(_root, _root.GetComponent<CanvasGroup>(),
                null, null, line, null, _next);
            box.BindLineScroll(viewport, input, null, _more.GetComponent<RectTransform>(), null);
            box.ApplyLayout(new PlayDialogueLayout {
                fitLine = true, lineSizeDelta = new Vector2(1230, 106),
                lineFontSize = 27, lineAlignment = TextAlignmentOptions.TopLeft,
                lineTextWrappingMode = TextWrappingModes.Normal
            });
            box.SetShown(true);
            box.PrimeText("시작", null, false, false);
            var pages = input.GetComponent<PlayLineScroll>();
            Assert.That(box.TryReplaceDisplayedBody(_before, LongText), Is.False);
            Assert.That(box.TryReplaceDisplayedBody(line, LongText));
            Assert.That(pages.Turn(1));
            Assert.That(box.TryReplaceDisplayedBody(line, LongText));
            Assert.That(pages.Page, Is.EqualTo(1));
            Assert.That(box.TryReplaceDisplayedBody(line, "짧은 문장"));
            Assert.That(pages.Page, Is.Zero);
            Assert.That(pages.PageCount, Is.EqualTo(1));
            Assert.That(_next.activeSelf && !_more.activeSelf);
        }

        [Test]
        public void ReflowKeepsTheSameVisiblePassage()
        {
            _stack.Render(Array.Empty<string>(), LongText);
            _stack.SetShown(true);
            var pages = _stack.Pages;
            _line.maxVisibleCharacters = int.MaxValue;
            pages.SetCompleted(true);
            Assert.That(pages.Turn(1));
            int anchor = pages.FirstCharacter;
            _stack.SetTextScale(1.3f);
            Assert.That(_line.fontSize, Is.EqualTo(StackFontSize * 1.3f).Within(.01f));
            Assert.That(_line.textInfo.characterInfo[anchor].pageNumber, Is.EqualTo(pages.Page));
            Assert.That(_line.maxVisibleCharacters, Is.EqualTo(int.MaxValue));
            Assert.That(_line.text, Is.EqualTo(LongText));
            _stack.SetTextScale(.8f);
            _stack.SetTextScale(1f);
            Assert.That(pages.FirstCharacter, Is.EqualTo(anchor), "연속 확대 후 원래 글자를 유지");
            _stack.Render(Array.Empty<string>(), LongText);
            Assert.That(pages.Page, Is.Zero, "다시 재생한 같은 대사는 첫 면부터 시작");
        }

        [Test]
        public void StackKeepsPreviousLinesUntilAnAuthoredBreak()
        {
            string[] previous = { "???: ……", "마루: 박수는?" };
            _stack.Render(previous, "다인: 수레가 도착한 다음에 치겠습니다.");
            _stack.SetShown(true);
            Assert.That(_before.text, Is.EqualTo(string.Join("\n", previous)));
            Assert.That(_line.rectTransform.offsetMax.y, Is.LessThan(0));
            _stack.ObserveLine(new[] { "stack", "nvlpage" });
            _stack.Render(previous, "마루: 박수는?");
            Assert.That(_before.text, Is.Empty);
            Assert.That(_line.rectTransform.offsetMax.y, Is.Zero);
            _stack.ObserveLine(new[] { "stack" });
            _stack.Render(new[] { previous[0], previous[1], previous[1] }, "다인: 아직이에요.");
            Assert.That(_before.text, Is.EqualTo(previous[1]));
        }

        [Test]
        public void HiddenAndPassThroughLinesHaveDifferentBoundaries()
        {
            _stack.ObserveLine(new[] { "stack", "boxhide" });
            _stack.Render(Array.Empty<string>(), "비공개");
            _stack.SetVisibleImmediate(true);
            Assert.That(_stack.Group.alpha, Is.Zero);
            _stack.ObserveLine(new[] { "stack" }); // 시크가 지나간 대사. Render는 호출되지 않는다.
            _stack.ObserveLine(new[] { "stack" });
            _stack.Render(new[] { "비공개", "공개" }, "현재");
            _stack.SetVisibleImmediate(true);
            Assert.That(_before.text, Is.EqualTo("공개"));
            Assert.That(_stack.Group.alpha, Is.EqualTo(1f));
        }

        [Test]
        public void OverflowingNewSentenceStartsOnAnEmptyPage()
        {
            _stack.Render(new[] { "질문" }, LongText);
            _stack.SetShown(true);
            Assert.That(_stack.Pages.IsOverflowing);
            Assert.That(_before.text, Is.Empty);
            Assert.That(_line.rectTransform.offsetMax.y, Is.Zero);
            _stack.SetShown(false);
            Assert.That(_more.activeSelf || _next.activeSelf, Is.False);
            Assert.That(_line.raycastTarget, Is.False);
        }
    }
}
