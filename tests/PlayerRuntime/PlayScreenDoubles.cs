using System;

// .NET에서 공통 PlayScreenControls의 실제 이벤트 연결을 검사하는 최소 화면과 재생 경계.
public sealed class PlaybackSettings
{
    public float speedupModeMultiplier = 8f;
    public float speedupModeMinMultiplier = 1f, speedupModeMaxMultiplier = 16f;
    public float[] slowRateChoices = { 0.5f };
    public float autoModeDelaySeconds = 1.5f;
}

namespace Ked.Samples.UI
{
    public sealed partial class UIManager
    {
        public readonly PlayScreen Screen = new();
        public object CurrentRoot;
        public bool HasPanel;
        public T GetUI<T>() where T : class => Screen as T;
    }

    public sealed class PlayScreen
    {
        public event Action AdvanceClicked, AutoClicked, SpeedClicked, RollbackClicked;
        public event Action HideClicked, RestoreClicked, FoldClicked;
        public void Advance() => AdvanceClicked?.Invoke();
        public void Auto() => AutoClicked?.Invoke();
        public void Speed() => SpeedClicked?.Invoke();
        public void Rollback() => RollbackClicked?.Invoke();
        public void Hide() => HideClicked?.Invoke();
        public void Restore() => RestoreClicked?.Invoke();
        public void Fold() => FoldClicked?.Invoke();

        public PlayDialogueBox Dialogue = new();
        public bool IsHudHidden, Folded;
        public string Label;
        public int Markers;
        public (bool, bool, float) Modes;
        public void SetModes(bool auto, bool fast, float speed) => Modes = (auto, fast, speed);
        public void SetHudHidden(bool value) => IsHudHidden = value;
        public void SetQuickFolded(bool value) => Folded = value;
        public void SetChapterLabel(string label) => Label = label;
        public void SetNextMarkerVisible(bool visible) { if (visible) Markers++; }
    }

    public sealed class AdvanceInputPoller
    {
        public Func<bool> InputBlocked { get; set; }
    }

    public sealed class PresentationRuntime
    {
        public IPlaybackHost Host;
        public readonly PlaybackRuntimeState State = new();
        public PresentationRuntime LineFlow => this;
        public PresentationRuntime AdvanceDispatcher => this;
        public readonly BacklogRecorder Log = new();
        public readonly SeekState Seek = new();
        public readonly RollbackHistory History = new();
        public readonly LineVoiceController Voice = new();
        public PlaybackFeatureController Features { get; }

        public PresentationRuntime()
        {
            Features = new PlaybackFeatureController(State, new PlaybackClock(), new LineDisplayState(), Seek,
                new EllipsisBreathTypewriter(), Log, new AutoAdvanceScheduler(), new RapidSkipController(),
                new EpisodeSkipController(), History, Voice);
        }

        public void Record(string id, string voice = null)
        {
            new LineBoundary(Log, History).CommitLineEntered(new LineMeta(id, null, id + " body"), voice,
                LineRecordPolicy.Resolve(SeekKind.None));
        }

        public event Action LineDisplayed;
        public void Display() => LineDisplayed?.Invoke();
        public int Advances;
        public void DispatchAdvance() => Advances++;
    }
}
