using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ked.Progression.Save;
using Ked.Samples.UI;
using NUnit.Framework;

namespace Ked.Samples.UI
{
    public sealed class SaveSlotsPage
    {
        public const int SlotsPerPage = 6;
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
        public event Action<int> CardClicked;
        public void Present(Model model) => Current = model;
        public void Next() => NextClicked?.Invoke();
        public void Previous() => PreviousClicked?.Invoke();
        public void Click(int i) => CardClicked?.Invoke(i);
    }

    public sealed class SaveSlotCard
    {
        public sealed class Model
        {
            public bool Filled, IsNewSlot, Selectable, Selected;
            public int Number, PlaySeconds;
            public string Title, Chapter;
            public DateTime SavedAtUtc;
        }
    }
}

public sealed class SaveSlotControlsTests
{
    private sealed class Slots : ISaveSlots
    {
        public bool CanSave { get; set; } = true;
        public bool Readable = true, Loadable = true;
        public readonly List<SaveSlotEntry> Entries = new();
        public int Creates, Reads, Loads;
        public string Overwritten;
        public TaskCompletionSource<bool> Pending;
        public bool TryReadSlots(out IReadOnlyList<SaveSlotEntry> slots)
        {
            slots = Entries;
            return Readable;
        }
        public bool CanLoad(string id) { Reads++; return Loadable; }
        public bool TryCreate()
        {
            Creates++;
            Entries.Add(new SaveSlotEntry { Id = "new", SavedAtUtc = "2026-12-22T22:00:00Z" });
            return true;
        }
        public bool TryOverwrite(string id) { Overwritten = id; return true; }
        public async Task<bool> LoadAsync(string id, Action start)
        {
            Loads++;
            bool loaded = Pending == null || await Pending.Task;
            if (loaded) start();
            return loaded;
        }
    }

    private Slots _slots;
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
        _modals = new ModalControls(_ui, _ => new UIPresentationSpec());
        _page = new SaveSlotsPage();
        _transitions = 0;
        _controls = new SaveSlotControls(_slots, _modals, () => { _transitions++; _controls.Unbind(); });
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
                Id = "slot" + i, Preview = "line" + i, SavedAtUtc = $"2026-12-22T0{i}:00:00Z"
            });
    }

    [Test]
    public void NewSlotOnNextPageAndOverwriteUseDifferentRequests()
    {
        Fill(6);
        _controls.Present(_page, true);
        Assert.AreEqual(1, _page.Current.Page);
        Assert.IsTrue(_page.Current.Cards[0].IsNewSlot);
        Assert.AreEqual(0, _page.Current.FocusCard);
        _page.Click(-1);
        Assert.IsNull(_ui.TopPanel);
        _page.Previous();
        Assert.AreEqual("line6", _page.Current.Cards[0].Title);
        _page.Click(6);
        Assert.IsNull(_ui.TopPanel);
        _page.Click(0);
        Assert.AreEqual(ConfirmPanel.Question.Overwrite, _ui.Confirm.Current.Question);
        _ui.Confirm.Answer(false);
        Assert.IsNull(_slots.Overwritten);
        _page.Next();
        _page.Click(0);
        Assert.AreEqual(ConfirmPanel.Question.Save, _ui.Confirm.Current.Question);
        Assert.AreEqual(7, _ui.Confirm.Current.SlotNumber);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(1, _slots.Creates);
        Assert.AreEqual(0, _page.Current.Page);
        Assert.AreEqual(NoticePanel.Message.Saved, _ui.Notice.Current.Message);
        _ui.Notice.Acknowledge();
        _page.Click(1);
        _ui.Confirm.Answer(true);
        Assert.AreEqual("slot6", _slots.Overwritten);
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
        Fill(7);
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
        Assert.AreEqual(7, _slots.Reads);
        Assert.IsFalse(_page.Current.Cards[0].Selectable);
        Assert.IsTrue(_page.Current.Cards[1].Selectable);
        Assert.AreEqual(0, _transitions);
    }
}
