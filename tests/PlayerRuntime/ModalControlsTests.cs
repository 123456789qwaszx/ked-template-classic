using System;
using System.Collections.Generic;
using Ked.Samples.UI;
using NUnit.Framework;
using Question = Ked.Samples.UI.ConfirmPanel.Question;
using Message = Ked.Samples.UI.NoticePanel.Message;

public sealed class ModalControlsTests
{
    private UIManager _ui;
    private ModalControls _modals;
    private List<UIBase> _closed;

    [SetUp]
    public void SetUp()
    {
        _ui = new UIManager();
        _closed = new List<UIBase>();
        _modals = new ModalControls(_ui, _ => new UIPresentationSpec(), _closed.Add);
    }

    [TearDown]
    public void TearDown() => _modals.Dispose();

    [Test]
    public void AcceptClosesFirstAndAllowsImmediateNotice()
    {
        var menu = new UIBase();
        _ui.PushOther(menu);
        int calls = 0;
        _modals.Confirm(Question.Overwrite, () =>
        {
            Assert.AreSame(menu, _ui.TopPanel);
            Assert.AreEqual(0, _ui.Confirm.Subscribers);
            calls++;
            _modals.Notice(Message.Saved, 1);
        }, 7);
        Assert.AreEqual(7, _ui.Confirm.Current.SlotNumber);
        _ui.Confirm.Answer(true);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(1, calls);
        Assert.AreSame(_ui.Notice, _ui.TopPanel);
        Assert.AreEqual(1, _ui.Notice.Current.SlotNumber);
        _ui.Notice.Acknowledge();
        _ui.Notice.Acknowledge();
        Assert.AreSame(menu, _ui.TopPanel);
        Assert.IsFalse(_modals.TryCancel());
    }

    [Test]
    public void EscapeCancelsOnlyTheTopModalAndCoveredButtonsAreIgnored()
    {
        _modals.Confirm(Question.Load, () => Assert.Fail("가려진 창이 수락됨"));
        _modals.Notice(Message.LoadFailed);
        _ui.Confirm.Answer(true);
        Assert.AreSame(_ui.Notice, _ui.TopPanel);
        Assert.IsTrue(_modals.TryCancel());
        Assert.AreSame(_ui.Confirm, _ui.TopPanel);
        Assert.IsTrue(_modals.TryCancel());
        Assert.IsFalse(_modals.TryCancel());
        Assert.AreEqual(0, _ui.Confirm.Subscribers + _ui.Notice.Subscribers);
    }

    [Test]
    public void ReopeningReplacesPreviousActionAndCleansPoppedViews()
    {
        _modals.Confirm(Question.Fork, () => Assert.Fail("이전 동작 실행"));
        var other = new UIBase();
        _ui.PushOther(other);
        _modals.Notice(Message.SaveFailed);
        _modals.Notice(Message.SkipUnavailable);
        Assert.AreEqual(1, _ui.Notice.Subscribers);
        int calls = 0;
        _modals.Confirm(Question.SkipEpisode, () => calls++);
        CollectionAssert.AreEqual(new[] { other }, _closed);
        Assert.AreEqual(0, _ui.Notice.Subscribers);
        Assert.AreEqual(1, _ui.Confirm.Subscribers);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(1, calls);
    }

    [Test]
    public void CancelAndExternalCloseDiscardPendingActions()
    {
        _modals.Confirm(Question.ReturnToTitle, () => Assert.Fail());
        _ui.Confirm.Answer(false);
        Assert.IsNull(_ui.TopPanel);
        _modals.Confirm(Question.Load, () => Assert.Fail());
        _modals.Notice(Message.Saved);
        while (_ui.TopPanel != null)
            _ui.PopPanel(_modals.OnPanelClosed);
        Assert.AreEqual(0, _ui.Confirm.Subscribers + _ui.Notice.Subscribers);
    }

    [Test]
    public void AcceptMayAskAnotherQuestionOnTheSamePanel()
    {
        int calls = 0;
        _modals.Confirm(Question.Save, () => _modals.Confirm(Question.Overwrite, () => calls++));
        _ui.Confirm.Answer(true);
        Assert.AreEqual(0, calls);
        Assert.AreEqual(Question.Overwrite, _ui.Confirm.Current.Question);
        _ui.Confirm.Answer(true);
        Assert.AreEqual(1, calls);
    }

    [Test]
    public void DisposeDetachesBothPanelsWithoutExecutingActions()
    {
        _modals.Confirm(Question.Fork, () => Assert.Fail());
        _modals.Notice(Message.ForkFailed);
        _modals.Dispose();
        Assert.AreEqual(0, _ui.Confirm.Subscribers + _ui.Notice.Subscribers);
        Assert.IsFalse(_modals.TryCancel());
        Assert.Throws<ObjectDisposedException>(() => _modals.Notice(Message.Saved));
    }
}
