using System;

// .NET에서 공통 PlayScreenControls의 실제 이벤트 연결을 검사하는 최소 화면과 재생 경계.
public sealed class PlaybackSettings
{
    public float speedupModeMultiplier = 8f;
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
        public PresentationRuntime Features => this;
        public event Action LineDisplayed;
        public void Display() => LineDisplayed?.Invoke();
        public int Advances, Targets;
        public bool HasTarget;
        public void DispatchAdvance() => Advances++;
        public void ToggleAuto() => State.SetAutoModeEnabled(!State.IsAutoMode);
        public void ToggleSpeedUpMode() => State.SetSpeedUpModeEnabled(!State.IsSpeedUpMode);
        public void SetSpeedUpMultiplier(float multiplier) => State.PlaybackSettings.speedupModeMultiplier = multiplier;
        public bool RequestRollbackOneStep() { Targets++; return HasTarget; }
    }
}
