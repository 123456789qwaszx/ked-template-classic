using System;
using System.Threading;
using System.Threading.Tasks;
using Ked.Presentation.Core;
using Ked.Samples.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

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
        _controls = CreateControls();
        _controls.Present(true);
    }

    [TearDown]
    public void TearDown()
    {
        _controls.Dispose();
        Input.SpaceDown = false;
        Awaitable.Step();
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

    [TestCase(2f)]
    [TestCase(4f)]
    [TestCase(8f)]
    public void ToolbarAndKeyboardToggleTheSameConfiguredSpeed(float multiplier)
    {
        _runtime.Features.SetSpeedUpMultiplier(multiplier);
        Screen.Speed();
        _controls.RefreshModes();
        Assert.AreEqual((false, true, multiplier), Screen.Modes);
        _runtime.Features.ToggleSpeedUpMode();
        _controls.RefreshModes();
        Assert.AreEqual((false, false, multiplier), Screen.Modes);
        _runtime.Features.ToggleSpeedUpMode();
        Screen.Speed();
        Assert.IsFalse(_runtime.State.IsSpeedUpMode);
        Assert.AreEqual(multiplier, _runtime.State.PlaybackSettings.speedupModeMultiplier);
    }

    [Test]
    public void RollbackRequiresRunningHostAndTarget()
    {
        _runtime.Record("one");
        _runtime.Record("two");
        _controls.RefreshModes();
        Assert.IsFalse(Screen.CanRollback);
        Screen.Rollback();
        var host = new Host();
        _runtime.Host = host;
        _controls.RefreshModes();
        Assert.IsFalse(Screen.CanRollback);
        Screen.Rollback();
        Assert.IsFalse(_runtime.Seek.IsSeeking);
        _runtime.History.ClearRollbackPoints();
        _runtime.History.AddRollbackPoint(new LineMeta("one", null, "one body"));
        host.IsRunning = true;
        _controls.RefreshModes();
        Assert.IsFalse(Screen.CanRollback, "Backlog from earlier scenes does not supply a rollback target.");
        Screen.Rollback();
        Assert.AreEqual(0, host.Replays);
        _runtime.History.AddRollbackPoint(new LineMeta("two", null, "two body"));
        _controls.RefreshModes();
        Assert.IsTrue(Screen.CanRollback);
        Screen.Rollback();
        Assert.AreEqual(SeekKind.Rollback, _runtime.Seek.Kind);
        Assert.AreEqual(1, host.Replays);
        _controls.RefreshModes();
        Assert.IsFalse(Screen.CanRollback);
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
    public void TrayClosesOnAdvanceUnlessPinnedAndEscapeClearsThePin()
    {
        Assert.True(Screen.Folded);
        Screen.Fold();
        Assert.False(Screen.Folded);
        BeginPages();
        Assert.True(Screen.Folded);
        Screen.Fold();
        Screen.Pin();
        BeginPages();
        Assert.True(Screen.Pinned);
        Assert.False(Screen.Folded);
        Screen.Options.IsShowing = true;
        Assert.False(_controls.TryCloseTray());
        Screen.Options.IsShowing = false;
        Assert.True(_controls.TryCloseTray());
        Assert.False(Screen.Pinned);
        Assert.True(Screen.Folded);
        Assert.False(_controls.TryCloseTray());
    }

    [Test]
    public void ToolbarHonorsReadOnlySkipAndStopsAtChoice()
    {
        bool read = false;
        _runtime.Features.AllowRapidSkip = () => read;
        _controls.CanSave = () => true;
        _controls.RefreshModes();
        Assert.True(Screen.CanSave);
        Assert.False(Screen.CanSkip);
        Screen.Auto();
        Screen.Skip();
        Assert.True(_runtime.State.IsAutoMode);
        Assert.False(_runtime.State.IsRapidSkipMode);
        read = true;
        Screen.Skip();
        _controls.RefreshModes();
        Assert.True(Screen.Skipping);
        Assert.False(_runtime.State.IsAutoMode);
        Screen.Options.IsShowing = true;
        _controls.RefreshModes();
        Assert.False(Screen.Skipping);
        Assert.False(Screen.CanSave);
        Assert.False(Screen.CanSkip);
        Screen.Options.IsShowing = false;
        Screen.Auto();
        Screen.Options.IsShowing = true;
        _controls.RefreshModes();
        Assert.False(_runtime.State.IsAutoMode);
    }

    [Test]
    public void ResumeAfterChoiceKeepsOnlyExistingAutoAndBlocksInputUntilAnswer()
    {
        _controls.ResumeAutoAfterChoice = () => true;
        Screen.Options.IsShowing = true;
        _controls.RefreshModes();
        Assert.False(_runtime.State.IsAutoMode);
        Screen.Options.IsShowing = false;
        _controls.RefreshModes();
        Assert.False(_runtime.State.IsAutoMode);

        Screen.Auto();
        Screen.Options.IsShowing = true;
        _controls.RefreshModes();
        Assert.True(_poller.InputBlocked());
        Screen.Advance();
        Assert.Zero(_runtime.Advances);
        Screen.Options.IsShowing = false;
        _controls.RefreshModes();
        Assert.False(_poller.InputBlocked());
        Assert.True(_runtime.State.IsAutoMode);

        Screen.Options.IsShowing = true;
        _controls.ResumeAutoAfterChoice = () => false;
        _controls.RefreshModes();
        Assert.False(_runtime.State.IsAutoMode);
    }

    [Test]
    public void StopAndUnbindKeepAllPlaybackButtonsInSync()
    {
        Screen.Speed();
        Screen.Skip();
        Screen.Auto();
        Assert.False(_runtime.State.IsRapidSkipMode);
        Screen.Stop();
        Assert.False(_runtime.State.IsAutoMode);
        Assert.False(_runtime.State.IsSpeedUpMode);
        Screen.Skip();
        Screen.Stop();
        Assert.False(_runtime.State.IsRapidSkipMode);
        _controls.Unbind();
        Screen.Skip();
        Assert.False(_runtime.State.IsRapidSkipMode);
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
        using (var controls = CreateControls())
            Assert.IsTrue(_poller.InputBlocked());
        Assert.AreSame(other, _poller.InputBlocked);
        using (var controls = CreateControls())
            _poller.InputBlocked = null;
        Assert.IsNull(_poller.InputBlocked);
    }

    private PlayScreenControls CreateControls() =>
        new(_ui, _runtime, _runtime.State, _poller, _runtime.Typewriter);

    private ILineRevealHandler Reveal => _runtime.Typewriter.RevealHandlers[0];

    private PlayLineScroll BeginPages(bool stack = false, bool auto = false)
    {
        var line = stack ? Screen.Stack.Line : Screen.Dialogue.Line;
        var pages = stack ? Screen.Stack.Pages : Screen.Dialogue.Pages;
        var tags = auto ? new[] { "#auto" } : Array.Empty<string>();
        _runtime.Enter(new LinePresentationContext
        {
            Line = new EpisodeLine { Tags = tags },
            AdvanceMode = LineAdvancePolicy.Resolve(SeekKind.None, SeekLineDecision.NotSeeking, tags),
            Run = new LinePresentationRun(CancellationToken.None),
            LineText = line
        });
        line.textInfo.characterCount = 20;
        line.textInfo.pageInfo = new TMPro.TMP_PageInfo[] { new(), new() { firstCharacterIndex = 10 } };
        pages.BeginLine();
        pages.Fit(28, 0);
        pages.SetShown(true);
        Reveal.OnLineDisplayBegin();
        return pages;
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PageBoundaryWaitsForSpaceAndConsumesClickInSameFrame(bool stack)
    {
        var pages = BeginPages(stack);
        Assert.That(Reveal.OnCharacterWillAppear(9, default).Task.IsCompletedSuccessfully);
        Assert.IsFalse(pages.MoreBelow);
        var boundary = Reveal.OnCharacterWillAppear(10, default).Task;
        Assert.IsFalse(boundary.IsCompleted);
        Assert.IsTrue(pages.MoreBelow);
        Screen.Auto();
        Input.SpaceDown = true;
        Assert.IsTrue(_poller.InputBlocked());
        Assert.IsFalse(_runtime.State.IsAutoMode);
        Assert.AreEqual(1, pages.Page);
        pages.OnPointerClick(new PointerEventData());
        Assert.AreEqual(0, _runtime.Advances);
        Awaitable.Step();
        Assert.IsTrue(boundary.IsCompletedSuccessfully);
        Assert.IsFalse(pages.MoreBelow);
        _runtime.Display();
        Assert.IsFalse(_poller.InputBlocked(), "마지막 면에서는 Space를 재생 폴러가 처리한다.");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RereadingCancelsReaderAutoAndBlocksOnlyAuthoredAuto(bool auto)
    {
        var pages = BeginPages(auto: auto);
        _runtime.Display();
        pages.OnScroll(new PointerEventData { scrollDelta = new Vector2(0, -1) });
        Assert.AreEqual(1, pages.Page);
        var drag = new PointerEventData { position = new Vector2(0, -24), eligibleForClick = true };
        pages.OnBeginDrag(drag);
        pages.OnEndDrag(drag);
        Assert.IsFalse(drag.eligibleForClick);
        Assert.AreEqual(0, pages.Page);
        Screen.Auto();
        Assert.AreEqual(auto, _poller.InputBlocked());
        Assert.IsFalse(_runtime.State.IsAutoMode);
        pages.OnPointerClick(new PointerEventData());
        Assert.AreEqual(1, pages.Page);
        Assert.AreEqual(0, _runtime.Advances);
        Awaitable.Step();
        Assert.IsFalse(_poller.InputBlocked());
        pages.OnPointerClick(new PointerEventData());
        Assert.AreEqual(1, _runtime.Advances);
    }

    [Test]
    public void ShortViewportExtendsOnlyBelowTextAndRestoresWhenFontShrinks()
    {
        var pages = Screen.Dialogue.Pages;
        var line = Screen.Dialogue.Line;
        var viewport = new RectTransform { rect = new Rect(0, 0, 960, 50) };
        pages.Bind(viewport, line, null, null, null, null);
        pages.Fit(40, 0);
        Assert.AreEqual(0f, line.rectTransform.offsetMax.y);
        Assert.AreEqual(-9f, line.rectTransform.offsetMin.y, 0.001f);
        Assert.AreEqual(line.rectTransform.offsetMin.y, pages.transform.offsetMin.y);
        pages.Fit(28, 0);
        Assert.AreEqual(0f, line.rectTransform.offsetMin.y);
    }

    [Test]
    public void RepeatedReflowKeepsTheOriginalReadingAnchorUntilNewLine()
    {
        var pages = BeginPages();
        _runtime.Display();
        Assert.IsTrue(pages.Turn(1));
        Assert.AreEqual(10, pages.Anchor);
        var line = Screen.Dialogue.Line;
        line.textInfo.pageInfo[1].firstCharacterIndex = 8;
        pages.Fit(34, pages.Anchor);
        Assert.AreEqual(8, pages.FirstCharacter);
        Assert.AreEqual(10, pages.Anchor);
        line.textInfo.pageInfo[1].firstCharacterIndex = 10;
        pages.Fit(28, pages.Anchor);
        Assert.AreEqual(2, line.pageToDisplay);
        pages.BeginLine();
        Assert.AreEqual(0, pages.Anchor);
        Assert.AreEqual(1, line.pageToDisplay);
        Assert.IsFalse(pages.MoreBelow);
    }

    [Test]
    public void OptionsPreventWheelClickAndSpaceUntilClosed()
    {
        var pages = BeginPages();
        _runtime.Display();
        Screen.Options.IsShowing = true;
        _controls.RefreshModes();
        Input.SpaceDown = true;
        Assert.IsTrue(_poller.InputBlocked());
        pages.OnScroll(new PointerEventData { scrollDelta = new Vector2(0, -1) });
        pages.OnPointerClick(new PointerEventData());
        Assert.AreEqual(0, pages.Page);
        Screen.Options.IsShowing = false;
        _controls.RefreshModes();
        pages.OnPointerClick(new PointerEventData());
        Assert.AreEqual(1, pages.Page);
        Assert.AreEqual(0, _runtime.Advances);
    }

    [Test]
    public void SupersededWaitCannotClearNewPageAndSkipReleasesIt()
    {
        var pages = BeginPages();
        var first = Reveal.OnCharacterWillAppear(10, default).Task;
        BeginPages();
        var second = Reveal.OnCharacterWillAppear(10, default).Task;
        Awaitable.Step();
        Assert.IsTrue(first.IsCompletedSuccessfully);
        Assert.IsFalse(second.IsCompleted);
        Assert.IsTrue(pages.MoreBelow);
        _runtime.State.SetRapidSkipModeEnabled(true);
        Awaitable.Step();
        Assert.IsTrue(second.IsCompletedSuccessfully);
        Assert.IsFalse(pages.MoreBelow);
        Assert.IsTrue(Reveal.OnCharacterWillAppear(10, default).Task.IsCompletedSuccessfully);
    }

    [Test]
    public void DisposingDuringRevealRemovesHandlerAndEndsWait()
    {
        BeginPages();
        var pending = Reveal.OnCharacterWillAppear(10, default).Task;
        Assert.IsFalse(pending.IsCompleted);
        _controls.Dispose();
        Awaitable.Step();
        Assert.IsEmpty(_runtime.Typewriter.RevealHandlers);
        Assert.IsTrue(pending.IsCompletedSuccessfully);
        Assert.AreEqual(0, _runtime.Advances);
    }
}
