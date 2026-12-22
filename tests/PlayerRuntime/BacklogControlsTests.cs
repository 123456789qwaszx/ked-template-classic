using System;
using System.Linq;
using System.Threading.Tasks;
using Ked.Presentation.Core;
using Ked.Samples.UI;
using NUnit.Framework;

public sealed class BacklogControlsTests
{
    private sealed class Host : IPlaybackHost
    {
        public bool IsRunning { get; set; } = true;
        public int Replays;
        public Task RequestReplayAsync() { Replays++; return Task.CompletedTask; }
        public Task ExitAsync() => throw new InvalidOperationException();
    }

    private sealed class Script : IScriptLineLookup
    {
        public bool TryFindLine(string id, out EpisodeLine line)
        {
            line = id == "again" ? new EpisodeLine { Speaker = "서리" } : null;
            return line != null;
        }
    }

    private PresentationRuntime _runtime;
    private Host _host;
    private BacklogPanel _panel;
    private int _closed, _past, _pastChecks;
    private DialogueLogEntry Entry(int i) => _runtime.Features.Backlogs[i];

    [SetUp]
    public void SetUp()
    {
        _closed = _past = _pastChecks = 0;
        _host = new Host();
        _panel = new BacklogPanel();
        _runtime = new PresentationRuntime { Host = _host };
        _runtime.Log.Record(new LineMeta("past", null, "옛 대사"), "v0");
        _runtime.Log.MarkSceneBoundary();
        _runtime.Record("again", "v1");
        _runtime.Record("again", "missing");
        _runtime.Record("now");
    }

    private BacklogControls Open(BacklogJumpScope scope)
    {
        var controls = new BacklogControls(_runtime, new Script(), () => _closed++, scope)
        {
            CanJumpToPast = entry => { _pastChecks++; return true; },
            RequestPastJump = entry => _past++,
            PastJumpHint = "새 회차",
        };
        controls.Present(_panel, () => _closed++);
        return controls;
    }

    [TestCase(BacklogJumpScope.None, false, false)]
    [TestCase(BacklogJumpScope.CurrentScene, false, true)]
    [TestCase(BacklogJumpScope.All, true, true)]
    public void PlayerScopeControlsBothRowsAndClicks(BacklogJumpScope scope, bool past, bool current)
    {
        using var controls = Open(scope);
        var rows = _panel.Rows;
        Assert.AreEqual(past, rows[0].CanJump);
        Assert.AreEqual(current, rows[1].CanJump);
        Assert.IsFalse(rows[3].CanJump);
        Assert.AreEqual(past, _panel.Hint.Contains("새 회차"));
        Assert.AreEqual(!current, _panel.Hint == "");
        Assert.AreEqual("", rows[0].Speaker);
        Assert.AreEqual("옛 대사", rows[0].Text);
        Assert.AreEqual("서리", rows[1].Speaker);
        Assert.IsTrue(rows[0].HasVoice && rows[0].ShowDivider);
        Assert.IsTrue(rows[3].IsCurrent && !rows[3].ShowDivider && !rows[3].HasVoice);
        _panel.Jump(-1);
        _panel.Jump(4);
        _panel.Jump(3);
        _panel.Jump(0);
        Assert.AreEqual(past ? 1 : 0, _past);
        Assert.AreEqual(past ? 2 : 0, _pastChecks);
        Assert.AreEqual(0, _host.Replays + _closed);
        _panel.Jump(1);
        Assert.AreEqual(current ? 1 : 0, _host.Replays);
        Assert.AreEqual(_host.Replays, _closed);
    }

    [Test]
    public async Task HiddenButtonsDoNotBlockEditorOrLoseRepeatedLineOccurrence()
    {
        using var controls = Open(BacklogJumpScope.None);
        controls.Unbind();
        Assert.IsFalse(await controls.TryJumpInCurrentSceneAsync(Entry(0)));
        Assert.IsFalse(await controls.TryJumpInCurrentSceneAsync(Entry(3)));
        Assert.IsTrue(await controls.TryJumpInCurrentSceneAsync(Entry(2)));
        Assert.AreEqual(3, _runtime.Log.Entries.Count);
        Assert.IsTrue(_runtime.History.TakeRollbackTarget(out var target));
        Assert.AreEqual(2, target.occurrence);
        _runtime.Seek.ObserveLine("again");
        Assert.IsFalse(_runtime.Seek.LastObservedIsTarget);
        _runtime.Seek.ObserveLine("again");
        Assert.IsTrue(_runtime.Seek.LastObservedIsTarget);
        Assert.AreEqual(1, _host.Replays);
        Assert.AreEqual(1, _closed);
        Assert.AreEqual(0, _pastChecks);
    }

    [Test]
    public void NoPastProviderOrRevokedPermissionDoesNotFallBackToReplay()
    {
        using var controls = Open(BacklogJumpScope.All);
        controls.CanJumpToPast = _ => false;
        _panel.Jump(0);
        controls.RequestPastJump = null;
        controls.CanJumpToPast = _ => true;
        controls.Present(_panel, null);
        Assert.IsFalse(_panel.Rows[0].CanJump);
        Assert.IsTrue(_panel.Rows[1].CanJump);
        Assert.IsFalse(_panel.Hint.Contains("새 회차"));
        _panel.Jump(0);
        Assert.AreEqual(0, _past + _host.Replays + _closed);
    }

    [Test]
    public void VoiceIsIndependentOfJumpScopeAndTracksReopenFailureAndEnd()
    {
        using var controls = Open(BacklogJumpScope.None);
        _panel.Voice(0);
        Assert.AreEqual("v0", _runtime.Voice.Playing);
        controls.Unbind();
        _panel.Voice(1);
        controls.Present(_panel, null);
        Assert.IsTrue(_panel.Rows[0].VoicePlaying);
        _panel.Voice(1);
        _panel.Voice(2);
        _panel.Voice(3);
        Assert.AreEqual("v1", _runtime.Voice.Playing);
        Assert.IsTrue(_panel.Rows[1].VoicePlaying);
        Assert.IsFalse(_panel.Rows[0].VoicePlaying);
        _panel.Voice(1);
        Assert.IsNull(_runtime.Voice.Playing);
        _panel.Voice(0);
        _runtime.Voice.StopReplay();
        controls.RefreshVoice();
        Assert.IsFalse(_panel.Rows.Any(r => r.VoicePlaying));
    }

    [TestCase("preview")]
    [TestCase("seeking")]
    [TestCase("stopped")]
    public async Task RecheckRuntimeAfterOpening(string mode)
    {
        using var controls = Open(BacklogJumpScope.All);
        if (mode == "preview") _runtime.Features.SetTimePreview(true);
        if (mode == "seeking") _runtime.Seek.Begin(new SeekTarget(SeekKind.Load, "now", 1));
        if (mode == "stopped") _host.IsRunning = false;
        _panel.Jump(0);
        _panel.Jump(1);
        _panel.Voice(0);
        Assert.IsFalse(await controls.TryJumpInCurrentSceneAsync(Entry(1)));
        Assert.IsNull(_runtime.Voice.Playing);
        Assert.AreEqual(0, _past + _host.Replays + _closed);
        controls.Present(_panel, null);
        Assert.IsFalse(_panel.Rows.Any(r => r.CanJump || r.HasVoice));
    }

    [Test]
    public void ChangedSceneOrReplacedRowCannotRedirectOldButton()
    {
        using var controls = Open(BacklogJumpScope.All);
        _runtime.Log.MarkSceneBoundary();
        _panel.Jump(1);
        _runtime.Log.Restore(new[] { new DialogueLogEntry { lineId = "replacement", lineSequence = 0 } });
        _panel.Jump(0);
        _panel.Voice(0);
        Assert.IsNull(_runtime.Voice.Playing);
        Assert.AreEqual(0, _past + _host.Replays + _closed);
    }

    [Test]
    public async Task RebindingAndDisposalLeaveNoHandlers()
    {
        var controls = Open(BacklogJumpScope.All);
        controls.Present(_panel, () => _closed++);
        _panel.Close();
        _panel.Jump(0);
        controls.Dispose();
        _panel.Close();
        _panel.Jump(0);
        _panel.Voice(1);
        Assert.AreEqual(1, _closed);
        Assert.AreEqual(1, _past);
        Assert.IsNull(_runtime.Voice.Playing);
        Assert.IsFalse(await controls.TryJumpInCurrentSceneAsync(Entry(1)));
    }
}
