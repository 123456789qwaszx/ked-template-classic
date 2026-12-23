using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ked.Progression.Save;
using Ked.Samples.UI;
using NUnit.Framework;

namespace Ked.Samples.UI
{
    public sealed class SaveSlotsPage
    {
        public const int SlotsPerPage = 12;
        public enum Hint { Ready, NoSaves, Unreadable }
        public sealed class Model
        {
            public Hint Hint;
            public int Page, PageCount, FocusCard;
            public bool CanPrevious, CanNext;
            public SaveSlotCard.Model[] Cards;
        }
        public Model Current;
        public event Action PreviousClicked, NextClicked;
        public event Action<int> CardClicked, CardFocused;
        public void Present(Model model) => Current = model;
        public void Next() => NextClicked?.Invoke();
        public void Previous() => PreviousClicked?.Invoke();
        public void Focus(int i) => CardFocused?.Invoke(i);
        public void Click(int i) => CardClicked?.Invoke(i);
    }

    public sealed class SaveSlotCard
    {
        public sealed class Model
        {
            public bool Filled, IsNewSlot, Selectable, Selected, Latest, Locked, ReadOnly;
            public int Number, PlaySeconds;
            public string Title, Chapter, Line;
            public DateTime SavedAtUtc;
        }
    }
}

public sealed class SaveSlotControlsTests
{
    private sealed class FakeIndex : IClassicSlotIndex
    {
        private readonly Dictionary<string, int> _numbers = new();
        private int _last;
        public readonly HashSet<string> Locks = new();
        public bool RejectReserve, Unreadable;
        public bool Reserve(int number) => !RejectReserve && !_numbers.ContainsValue(number);

        public int Number(string id) => _numbers.TryGetValue(id, out int value) ? value : 0;
        public bool Locked(string id) => Locks.Contains(id);

        public bool Sync(IReadOnlyList<SaveSlotEntry> entries, string assignId = null, int assignNumber = 0)
        {
            if (Unreadable) return false;
            if (assignId != null && (assignNumber < 1 || _numbers.ContainsKey(assignId)
                || _numbers.ContainsValue(assignNumber) || !entries.Any(e => e.Id == assignId)))
                return false;

            foreach (string id in _numbers.Keys.Except(entries.Select(e => e.Id)).ToArray())
                _numbers.Remove(id);
            _last = Math.Max(_last, assignNumber);
            foreach (var entry in entries.OrderByDescending(e => e.SavedAtUtc, StringComparer.Ordinal))
            {
                if (!_numbers.ContainsKey(entry.Id))
                    _numbers.Add(entry.Id, entry.Id == assignId ? assignNumber : ++_last);
            }
            return true;
        }
    }

    private sealed class Slots : ISaveSlots
    {
        public bool CanSave { get; set; } = true;
        public bool Readable = true, Loadable = true;
        public readonly List<SaveSlotEntry> Entries = new();
        public int Creates, Loads;
        public readonly List<string> Reads = new();
        public string Overwritten;
        public TaskCompletionSource<bool> Pending;
        public bool TryReadSlots(out IReadOnlyList<SaveSlotEntry> slots)
        {
            slots = Entries;
            return Readable;
        }
        public bool CanLoad(string id) { Reads.Add(id); return Loadable; }
        public bool TryCreate()
        {
            Creates++;
            Entries.Add(new SaveSlotEntry { Id = "new" + Creates, DataKey = "saved" + Creates, SavedAtUtc = "2026-12-22T22:00:00Z" });
            return true;
        }
        public bool TryOverwrite(string id)
        {
            Overwritten = id;
            var row = Entries.Single(e => e.Id == id);
            row.SavedAtUtc = "2026-12-22T23:00:00Z";
            row.DataKey = "updated" + id;
            return true;
        }
        public async Task<bool> LoadAsync(string id, Action start)
        {
            Loads++;
            bool loaded = Pending == null || await Pending.Task;
            if (loaded) start();
            return loaded;
        }
    }

    private Slots _slots;
    private FakeIndex _index;
    private ModalControls _modals;
    private SaveSlotControls _controls;
    private UIManager _ui;
    private SaveSlotsPage _page;
    private int _transitions;

    [SetUp]
    public void Setup()
    {
        _ui = new UIManager();
        _slots = new Slots();
        _index = new FakeIndex();
        _modals = new ModalControls(_ui, _ => new UIPresentationSpec());
        _page = new SaveSlotsPage();
        _transitions = 0;
        _controls = new SaveSlotControls(_slots, _modals, () => { _transitions++; _controls.Unbind(); }, _index);
    }

    [TearDown]
    public void Cleanup()
    {
        _controls.Dispose();
        _modals.Dispose();
    }

    private void Fill(int count)
    {
        for (int i = 1; i <= count; i++)
            _slots.Entries.Add(new SaveSlotEntry
            {
                Id = "slot" + i, DataKey = "data" + i, Preview = "line" + i,
                SavedAtUtc = $"2026-12-22T{i:00}:00:00Z"
            });
    }

    [Test]
    public void NewSlotOnNextPageAndOverwriteUseDifferentRequests()
    {
        Fill(12);
        _controls.Present(_page, true);
        Assert.AreEqual(1, _page.Current.Page);
        Assert.IsTrue(_page.Current.Cards[0].IsNewSlot);
        Assert.AreEqual(0, _page.Current.FocusCard);
        _page.Click(-1);
        Assert.IsNull(_ui.TopPanel);
        _page.Previous();
        Assert.AreEqual("line12", _page.Current.Cards[0].Title);
        Assert.IsTrue(_page.Current.Cards[0].Latest);
        _page.Click(12);
        Assert.IsNull(_ui.TopPanel);
        _page.Click(0);
        Assert.AreEqual(ConfirmPanel.Question.Overwrite, _ui.Confirm.Current.Question);
        _ui.Confirm.Answer(false);
        Assert.IsNull(_slots.Overwritten);
        _page.Next();
        _page.Click(0);
        Assert.AreEqual(ConfirmPanel.Question.Save, _ui.Confirm.Current.Question);
        Assert.AreEqual(13, _ui.Confirm.Current.SlotNumber);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(1, _slots.Creates);
        Assert.AreEqual(1, _page.Current.Page);
        Assert.IsTrue(_page.Current.Cards[0].Selected);
        Assert.IsTrue(_page.Current.Cards[0].Latest);
        Assert.AreEqual(13, _index.Number("new1"));
        Assert.AreEqual(NoticePanel.Message.Saved, _ui.Notice.Current.Message);
        Assert.AreEqual(13, _ui.Notice.Current.SlotNumber);
        _ui.Notice.Acknowledge();
        _page.Previous();
        _page.Click(1);
        _ui.Confirm.Answer(true);
        Assert.AreEqual("slot11", _slots.Overwritten);
        Assert.AreEqual(2, _index.Number("slot11"));
        Assert.IsTrue(_page.Current.Cards[1].Selected);
        Assert.IsTrue(_page.Current.Cards[1].Latest);
        Assert.AreEqual(2, _ui.Notice.Current.SlotNumber);
    }

    [Test]
    public void FocusPreviewsWithoutOpeningAndNewSaveKeepsChosenNumber()
    {
        Fill(2);
        _controls.Present(_page, true);
        Assert.AreEqual(2, _page.Current.FocusCard);
        _page.Focus(7);
        Assert.IsNull(_ui.TopPanel);
        Assert.IsTrue(_page.Current.Cards[7].Selected);
        _page.Click(7);
        Assert.AreEqual(8, _ui.Confirm.Current.SlotNumber);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(8, _index.Number("new1"));
        Assert.IsTrue(_page.Current.Cards[2].IsNewSlot);
        Assert.IsTrue(_page.Current.Cards[7].Selected);
        _ui.Notice.Acknowledge();
        _controls.Present(_page, false);
        Assert.AreEqual(7, _page.Current.FocusCard);
        Assert.AreEqual("line2", _page.Current.Cards[0].Title);
        Assert.IsFalse(_page.Current.Cards[2].Selectable);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ReplacedDataUnderSameIdCannotBeOverwrittenOrLoaded(bool save)
    {
        Fill(1);
        _controls.Present(_page, save);
        _page.Click(0);
        Assert.AreEqual(save ? ConfirmPanel.Question.Overwrite : ConfirmPanel.Question.Load,
            _ui.Confirm.Current.Question);
        _slots.Entries[0].DataKey = "otherData";
        _ui.Confirm.Answer(true);
        Assert.IsNull(_slots.Overwritten);
        Assert.AreEqual(0, _slots.Loads);
        Assert.AreEqual(0, _transitions);
        Assert.AreEqual(save ? NoticePanel.Message.SaveFailed : NoticePanel.Message.LoadFailed,
            _ui.Notice.Current.Message);
    }

    [Test]
    public void EmptyNumberFilledDuringConfirmationCannotCreateOrOverwrite()
    {
        _controls.Present(_page, true);
        _page.Click(0);
        Assert.AreEqual(ConfirmPanel.Question.Save, _ui.Confirm.Current.Question);
        Fill(1);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(0, _slots.Creates);
        Assert.IsNull(_slots.Overwritten);
        Assert.AreEqual(NoticePanel.Message.SaveFailed, _ui.Notice.Current.Message);
    }

    [Test]
    public void LockAppliedDuringConfirmationPreventsOverwriteButPermitsLoad()
    {
        Fill(1);
        _controls.Present(_page, true);
        _page.Click(0);
        Assert.AreEqual(ConfirmPanel.Question.Overwrite, _ui.Confirm.Current.Question);
        _index.Locks.Add("slot1");
        _ui.Confirm.Answer(true);
        Assert.IsNull(_slots.Overwritten);
        Assert.AreEqual(NoticePanel.Message.SaveFailed, _ui.Notice.Current.Message);
        _ui.Notice.Acknowledge();
        SaveSlotControls.Target managed = null;
        _controls.Manage = target => managed = target;
        _page.Click(0);
        Assert.IsNull(_ui.TopPanel);
        Assert.IsTrue(managed.Locked);
        Assert.AreEqual(1, managed.Number);
        _controls.Present(_page, false);
        Assert.IsTrue(_page.Current.Cards[0].Locked);
        _page.Click(0);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(1, _slots.Loads);
    }

    [Test]
    public void ManagementRechecksCopyDestinationAndOriginalRecord()
    {
        Fill(1);
        _controls.Present(_page, false);
        var original = _controls.Current;
        Assert.IsTrue(_controls.CanManage(original, 2));
        _slots.Entries.Add(new SaveSlotEntry
        {
            Id = "other", DataKey = "otherData", SavedAtUtc = "2026-12-22T14:30:00Z"
        });
        Assert.IsFalse(_controls.CanManage(original, 2));
        Assert.IsTrue(_controls.CanManage(original, 3));
        _slots.Entries[0].Label = "Changed";
        Assert.IsFalse(_controls.CanManage(original));
    }

    [Test]
    public void UnavailableNumbersPermitOnlyVerifiedLoads()
    {
        Fill(2);
        _index.Unreadable = true;
        _controls.Present(_page, true);
        _page.Click(0);
        Assert.AreEqual(SaveSlotsPage.Hint.Unreadable, _page.Current.Hint);
        Assert.IsNull(_ui.TopPanel);
        _controls.Present(_page, false);
        Assert.IsTrue(_page.Current.Cards[0].ReadOnly);
        _controls.Manage = _ => Assert.Fail("Read-only records should not be editable.");
        _controls.OpenManager(0);
        _page.Click(0);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(1, _slots.Loads);
        Assert.IsNull(_slots.Overwritten);
    }

    [Test]
    public void FailureToReserveNumberPreventsCreatingASave()
    {
        _controls.Present(_page, true);
        _page.Click(8);
        _index.RejectReserve = true;
        _ui.Confirm.Answer(true);
        Assert.AreEqual(0, _slots.Creates);
        Assert.AreEqual(NoticePanel.Message.SaveFailed, _ui.Notice.Current.Message);
    }

    [Test]
    public void CanSaveRecheckedAfterConfirmationAndAfterClosing()
    {
        _controls.Present(_page, true);
        _page.Click(0);
        _slots.CanSave = false;
        _ui.Confirm.Answer(true);
        Assert.AreEqual(NoticePanel.Message.SaveFailed, _ui.Notice.Current.Message);
        _ui.Notice.Acknowledge();
        _slots.CanSave = true;
        _page.Click(0);
        _controls.Unbind();
        _ui.Confirm.Answer(true);
        _page.Click(0);
        Assert.AreEqual(0, _slots.Creates);
        Assert.IsNull(_ui.TopPanel);
    }

    [Test]
    public void InvalidSlotCannotBeOverwrittenEvenWhenItChangesDuringConfirmation()
    {
        Fill(1);
        _controls.Present(_page, true);
        _page.Click(0);
        _slots.Loadable = false;
        _ui.Confirm.Answer(true);
        Assert.IsNull(_slots.Overwritten);
        _ui.Notice.Acknowledge();
        _controls.Present(_page, true);
        Assert.IsFalse(_page.Current.Cards[0].Selectable);
        Assert.IsTrue(_page.Current.Cards[1].Selectable);
    }

    [Test]
    public void EmptyUnreadableAndIncompatibleSlotsCannotLoad()
    {
        _controls.Present(_page, false);
        Assert.AreEqual(SaveSlotsPage.Hint.NoSaves, _page.Current.Hint);
        Fill(1);
        _slots.Readable = false;
        _controls.Present(_page, true);
        Assert.AreEqual(SaveSlotsPage.Hint.Unreadable, _page.Current.Hint);
        _page.Click(0);
        _page.Click(1);
        _slots.Readable = true;
        _slots.Loadable = false;
        _controls.Present(_page, false);
        _page.Click(0);
        Assert.IsNull(_ui.TopPanel);
        Assert.IsFalse(_page.Current.Cards[0].Selectable);
    }

    [Test]
    public void RepeatedBindingLoadsOnceAndClosesAfterAcceptance()
    {
        Fill(1);
        _controls.Present(_page, false);
        _controls.Present(_page, false);
        _page.Click(0);
        Assert.AreEqual(ConfirmPanel.Question.Load, _ui.Confirm.Current.Question);
        _ui.Confirm.Answer(true);
        _page.Click(0);
        Assert.AreEqual(1, _slots.Loads);
        Assert.AreEqual(1, _transitions);
        Assert.IsNull(_ui.TopPanel);
    }

    [Test]
    public void PendingLoadBlocksClicksThenInvalidatesOnlyFailedSlot()
    {
        Fill(13);
        _slots.Pending = new TaskCompletionSource<bool>();
        _controls.Present(_page, false);
        _page.Click(0);
        _ui.Confirm.Answer(true);
        _page.Click(0);
        _page.Next();
        Assert.AreEqual(0, _page.Current.Page);
        Assert.IsFalse(_page.Current.Cards[0].Selectable);
        Assert.IsNull(_ui.TopPanel);
        _slots.Loadable = false;
        _slots.Pending.SetResult(false);
        Assert.AreEqual(NoticePanel.Message.LoadFailed, _ui.Notice.Current.Message);
        Assert.AreEqual(13, _slots.Reads.Count);
        Assert.AreEqual(2, _slots.Reads.Count(id => id == "slot13"));
        Assert.IsFalse(_page.Current.Cards[0].Selectable);
        Assert.IsTrue(_page.Current.Cards[1].Selectable);
        Assert.AreEqual(0, _transitions);
    }
}
