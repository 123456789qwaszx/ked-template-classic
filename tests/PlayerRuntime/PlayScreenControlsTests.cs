using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ked.Samples.UI;
using NUnit.Framework;
using UnityEngine;

public sealed class PlayScreenControlsTests
{
    private sealed class Host : IPlaybackHost
    {
        public bool IsRunning { get; set; }
        public int Replays;
        public Task RequestReplayAsync() { Replays++; return Task.CompletedTask; }
        public Task ExitAsync() => throw new InvalidOperationException();
    }

    private UIManager _ui;
    private PlayScreen Screen => _ui.Screen;
    private PresentationRuntime _runtime;
    private AdvanceInputPoller _poller;
    private PlayScreenControls _controls;

    [SetUp]
    public void SetUp()
    {
        _ui = new UIManager();
        _ui.CurrentRoot = Screen;
        _runtime = new PresentationRuntime();
        _poller = new AdvanceInputPoller();
        _controls = new PlayScreenControls(_ui, _runtime, _runtime.State, _poller, new[] { 2f, 4f, 8f });
        _controls.Present(true);
    }

    [TearDown]
    public void TearDown()
    {
        _controls.Dispose();
        Time.frameCount = 1;
    }

    [Test]
    public void ReplayBindsOnceAndLeavingDetachesButtonsAndLines()
    {
        string chapter = "시장";
        _controls.ChapterLabel = () => chapter;
        _controls.Present(false);
        Assert.AreEqual(chapter, Screen.Label);
        chapter = "도서관";
        _runtime.Display();
        Screen.Advance();
        Screen.Auto();
        _controls.RefreshModes();
        Assert.AreEqual(chapter, Screen.Label);
        Assert.AreEqual((true, false, 8f), Screen.Modes);
        _controls.Unbind();
        Screen.Advance();
        Screen.Auto();
        _runtime.Display();
        Assert.IsTrue(_runtime.State.IsAutoMode);
        Assert.AreEqual(1, Screen.Markers);
        Assert.AreEqual(1, _runtime.Advances);
    }

    [Test]
    public void SpeedCyclesAndKeepsLastChoiceWhenOff()
    {
        var saved = new List<float>();
        _controls.SaveSpeed = saved.Add;
        foreach (float multiplier in new[] { 2f, 4f, 8f })
        {
            Screen.Speed();
            _controls.RefreshModes();
            Assert.AreEqual((false, true, multiplier), Screen.Modes);
        }
        Screen.Speed();
        Assert.IsFalse(_runtime.State.IsSpeedUpMode);
        Assert.AreEqual(8f, _runtime.State.PlaybackSettings.speedupModeMultiplier);
        CollectionAssert.AreEqual(new[] { 2f, 4f, 8f }, saved);
        Screen.Speed();
        Assert.AreEqual(2f, saved[3]);
    }

    [Test]
    public void RollbackRequiresRunningHostAndTarget()
    {
        _runtime.Record("one");
        _runtime.Record("two");
        Screen.Rollback();
        var host = new Host();
        _runtime.Host = host;
        Screen.Rollback();
        Assert.IsFalse(_runtime.Seek.IsSeeking);
        _runtime.History.ClearRollbackPoints();
        _runtime.History.AddRollbackPoint(new LineMeta("one", null, "one body"));
        host.IsRunning = true;
        Screen.Rollback();
        Assert.AreEqual(0, host.Replays);
        _runtime.History.AddRollbackPoint(new LineMeta("two", null, "two body"));
        Screen.Rollback();
        Assert.AreEqual(SeekKind.Rollback, _runtime.Seek.Kind);
        Assert.AreEqual(1, host.Replays);
    }

    [Test]
    public void HudSurvivesReplayButReopensOnNewEntryAndFoldPersists()
    {
        Screen.Fold();
        Screen.Hide();
        _controls.Unbind();
        _controls.Present(false);
        Assert.IsTrue(Screen.IsHudHidden);
        Assert.IsTrue(_controls.UiOwnsInput);
        Screen.Restore();
        Assert.IsFalse(_controls.UiOwnsInput);
        Screen.Hide();
        _controls.Unbind();
        _controls.Present(true);
        Assert.IsFalse(Screen.IsHudHidden);
        Assert.IsTrue(Screen.Folded);
        Assert.AreEqual(0, _runtime.Advances);
    }

    [Test]
    public void PollerKeepsOneFrameGuardWithoutDelayingToolSeek()
    {
        _ui.CurrentRoot = null;
        Assert.IsTrue(_poller.InputBlocked());
        _ui.CurrentRoot = Screen;
        _ui.HasPanel = true;
        Time.frameCount = 10;
        Assert.IsTrue(_poller.InputBlocked());
        _ui.HasPanel = false;
        Time.frameCount++;
        Assert.IsFalse(_controls.UiOwnsInput);
        Assert.IsTrue(_poller.InputBlocked());
        Time.frameCount++;
        Assert.IsFalse(_poller.InputBlocked());
        _controls.IsTransitioning = () => true;
        Assert.IsTrue(_poller.InputBlocked());
    }

    [Test]
    public void DisposeReleasesOnlyItsOwnInputHook()
    {
        _controls.Dispose();
        Assert.IsNull(_poller.InputBlocked);
        Screen.Advance();
        _runtime.Display();
        Assert.AreEqual(0, _runtime.Advances + Screen.Markers);
        Func<bool> other = () => true;
        _poller.InputBlocked = other;
        using (var controls = new PlayScreenControls(_ui, _runtime, _runtime.State, _poller, Array.Empty<float>()))
            Assert.IsTrue(_poller.InputBlocked());
        Assert.AreSame(other, _poller.InputBlocked);
        using (var controls = new PlayScreenControls(_ui, _runtime, _runtime.State, _poller, Array.Empty<float>()))
            _poller.InputBlocked = null;
        Assert.IsNull(_poller.InputBlocked);
    }
}
