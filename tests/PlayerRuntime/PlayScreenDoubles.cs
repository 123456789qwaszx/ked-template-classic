using System;
using System.Collections.Generic;
using Ked.Presentation.Core;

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

    public sealed class PlayStackPanel
    {
        public readonly TMPro.TMP_Text Line = new();
        public readonly PlayLineScroll Pages = new();
        public void ObserveLine(IReadOnlyList<string> tags) { }
        public void RefreshSize() => Pages.RefreshSize();
    }

    public sealed class PlayOptionsBox
    {
        public bool IsShowing;
    }

    public sealed class PlayScreen
    {
        public event Action AdvanceClicked, AutoClicked, SpeedClicked, RollbackClicked;
        public event Action HideClicked, RestoreClicked, FoldClicked;
        public event Action PinClicked, StopClicked, SkipClicked;
        public void Pin() => PinClicked?.Invoke();
        public void Stop() => StopClicked?.Invoke();
        public void Skip() => SkipClicked?.Invoke();
        public void Advance() => AdvanceClicked?.Invoke();
        public void Auto() => AutoClicked?.Invoke();
        public void Speed() => SpeedClicked?.Invoke();
        public void Rollback() => RollbackClicked?.Invoke();
        public void Hide() => HideClicked?.Invoke();
        public void Restore() => RestoreClicked?.Invoke();
        public void Fold() => FoldClicked?.Invoke();

        public PlayDialogueBox Dialogue = new();
        public readonly PlayOptionsBox Options = new();
        public readonly PlayStackPanel Stack = new();
        public PlayScreen()
        {
            var advance = new UnityEngine.GameObject { Click = Advance };
            Dialogue.Pages.Bind(new UnityEngine.RectTransform(), Dialogue.Line, null, null, advance, null);
            Stack.Pages.Bind(null, Stack.Line, null, null, advance, null);
        }
        public PlayLineScroll ReadingPages => Stack.Pages.IsShown ? Stack.Pages : Dialogue.Pages;
        public bool TurnPage(int direction) => ReadingPages.Turn(direction);
        public bool IsHudHidden, Folded;
        public string Label;
        public int Markers;
        public (bool, bool, float) Modes;
        public bool Pinned, Skipping, OnlyRead, CanSave, CanSkip, CanRollback;
        public void SetModes(bool auto, bool fast, float speed, bool skipping, bool onlyRead)
        {
            Modes = (auto, fast, speed);
            Skipping = skipping;
            OnlyRead = onlyRead;
        }
        public void SetQuickAvailability(bool canSave, bool canSkip, bool canRollback) =>
            (CanSave, CanSkip, CanRollback) = (canSave, canSkip, canRollback);
        public void SetHudHidden(bool value) => IsHudHidden = value;
        public void SetQuickFolded(bool value, bool pinned) => (Folded, Pinned) = (value, pinned);
        public void SetChapterLabel(string label) => Label = label;
        public void SetNextMarkerVisible(bool visible)
        {
            if (visible) Markers++;
            Dialogue.Pages.SetCompleted(visible && !Stack.Pages.IsShown);
            Stack.Pages.SetCompleted(visible && Stack.Pages.IsShown);
        }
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
        public PresentationRuntime Unit => this;
        public int LastHistoryIndex => History.LastHistoryIndex;
        public bool IsSeeking => Seek.IsSeeking;
        public PresentationRuntime AdvanceDispatcher => this;
        public readonly BacklogRecorder Log = new();
        public readonly SeekState Seek = new();
        public readonly RollbackHistory History = new();
        public readonly LineVoiceController Voice = new();
        public readonly EllipsisBreathTypewriter Typewriter = new();
        public PlaybackFeatureController Features { get; }

        public PresentationRuntime()
        {
            Features = new PlaybackFeatureController(State, new PlaybackClock(), new LineDisplayState(), Seek,
                Typewriter, Log, new AutoAdvanceScheduler(), new RapidSkipController(),
                new EpisodeSkipController(), History, Voice);
        }

        public void Record(string id, string voice = null)
        {
            new LineBoundary(Log, History).CommitLineEntered(new LineMeta(id, null, id + " body"), voice,
                LineRecordPolicy.Resolve(SeekKind.None));
        }

        public LinePresentationContext StudioLine { get; private set; }
        public LinePresentationContext DisplayedLine { get; private set; }
        public event Action<EpisodeLine, bool> LineEntering;
        public event Action LineDisplayed;
        public void Enter(LinePresentationContext context)
        {
            DisplayedLine = null;
            StudioLine = context;
            LineEntering?.Invoke(context.Line, true);
        }
        public void Display()
        {
            DisplayedLine = StudioLine;
            LineDisplayed?.Invoke();
        }
        public int Advances;
        public void DispatchAdvance() => Advances++;
    }
}
