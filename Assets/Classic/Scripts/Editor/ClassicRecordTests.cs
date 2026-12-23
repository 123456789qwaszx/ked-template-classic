using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicRecordTests
    {
        private const string Root = "Assets/Classic/UI/Screens/Record/Prefabs/";
        private GameObject _panel;

        [SetUp]
        public void Setup()
        {
            _panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "RecordPanel.prefab"));
            _panel.SetActive(true);
            _panel.GetComponent<RecordPanel>().EnsureInitialized();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_panel);

        [TestCase(true)]
        [TestCase(false)]
        public void TwelveDistinctCardsRouteOpenAndManageSeparately(bool save)
        {
            var panel = _panel.GetComponent<RecordPanel>();
            SaveSlotsPage page = save ? (SaveSlotsPage)panel.GetComponentInChildren<SavePage>(true) :
                panel.GetComponentInChildren<LoadPage>(true);
            Assert.That(page.transform.parent, Is.EqualTo(panel.PageRoot));
            page.gameObject.SetActive(true);
            page.EnsureInitialized();
            var items = Enumerable.Range(1, 12).Select(n => new SaveSlotCard.Model
            {
                Number = n, Filled = true, Selectable = true, Locked = n == 12,
                Selected = n == 12, Latest = n == 1, Title = "방송 " + n
            }).ToArray();
            var model = new SaveSlotsPage.Model { Cards = items, PageCount = 1 };
            page.Present(model);
            page.Present(model);
            var cards = page.GetComponentsInChildren<SaveSlotCard>(true).OrderBy(c => c.Index).ToArray();
            Assert.AreEqual(12, cards.Length);
            Assert.AreEqual(12, cards.Select(c => c.Selectable).Distinct().Count());
            Assert.IsTrue(page.ManageSlots.gameObject.activeSelf);
            Assert.IsTrue(KedUIUtil.FindChild<Transform>(cards[0], "CardLatest").gameObject.activeSelf);
            var last = cards[11];
            Assert.IsTrue(KedUIUtil.FindChild<Transform>(last, "CardSelected").gameObject.activeSelf);
            Assert.IsTrue(KedUIUtil.FindChild<Transform>(last, "CardLocked").gameObject.activeSelf);
            Assert.AreEqual("12", KedUIUtil.FindChild<TMP_Text>(last, "CardNumberText").text);
            int opened = -1, managed = -1, clicks = 0;
            page.CardClicked += n => { opened = n; clicks++; };
            page.Manage = n => managed = n;
            var more = KedUIUtil.FindChild<Button>(last, "More");
            more.onClick.Invoke();
            Assert.AreEqual(11, managed);
            Assert.AreEqual(-1, opened);
            last.Selectable.onClick.Invoke();
            Assert.AreEqual(11, opened);
            Assert.AreEqual(1, clicks);
            items[11].ReadOnly = true;
            page.Present(model);
            Assert.IsFalse(more.gameObject.activeSelf);
            Assert.IsFalse(page.ManageSlots.gameObject.activeSelf);
            var detail = KedUIUtil.FindChild<TMP_Text>(page, "DetailTitle");
            StringAssert.StartsWith("방송 12", detail.text);

            items[0].ReadOnly = true;
            items[11].ReadOnly = false;
            page.Present(model);
            Assert.IsTrue(more.gameObject.activeSelf);
            Assert.IsTrue(page.ManageSlots.gameObject.activeSelf);
            Assert.IsTrue(page.ManageSlots.interactable);
            StringAssert.StartsWith("12", detail.text);
            page.ManageSlots.onClick.Invoke();
            Assert.AreEqual(-1, managed);
            Assert.AreEqual(1, clicks);

            items[11].Selected = false;
            page.Present(model);
            Assert.IsFalse(page.ManageSlots.gameObject.activeSelf);
        }

        [Test]
        public void TitleHidesSavingAndKeepsAllLoadSourcesWhenEmpty()
        {
            var panel = _panel.GetComponent<RecordPanel>();
            panel.Present(null, "견본", true, false, false);
            Assert.IsFalse(KedUIUtil.FindChild<Button>(panel, "RecordTab_0").gameObject.activeSelf);
            var page = panel.GetComponentInChildren<LoadPage>(true);
            page.gameObject.SetActive(true);
            page.EnsureInitialized();
            page.Present(new SaveSlotsPage.Model
            {
                Hint = SaveSlotsPage.Hint.NoSaves, PageCount = 1,
                Cards = Enumerable.Range(1, 12).Select(n => new SaveSlotCard.Model { Number = n }).ToArray()
            });
            Assert.IsFalse(KedUIUtil.FindChild<Transform>(page, "SlotGrid").gameObject.activeSelf);
            Assert.IsTrue(KedUIUtil.FindChild<TMP_Text>(page, "SlotHint").gameObject.activeSelf);
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(KedUIUtil.FindChild<Button>(page, "Source" + i).gameObject.activeSelf);
        }
    }
}
