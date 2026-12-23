using System;
using System.Collections.Generic;

// 재생 제어기와 기록·시크는 실제 구현을 사용하고 화면, 오디오와 프레임 처리는 대체한다.
public sealed class EllipsisBreathTypewriter
{
    public List<ILineRevealHandler> RevealHandlers { get; set; } = new();
    public void SetSpeedMultiplier(float value) { }
}
public sealed class LineDisplayState
{
    public bool IsLineFullyShown, IsLineAutoAdvancePending, IsLineAutoHoldElapsed;
    public void ConsumeLineAutoAdvance() { }
}
public sealed class AutoAdvanceScheduler
{
    public void Tick() { }
    public bool TryDispatchLineAutoAdvance() => false;
    public void ResetAutoAdvanceTimer() { }
}
public sealed class RapidSkipController
{
    public void SetHeld(bool held) { }
    public void Tick() { }
}
public sealed class EpisodeSkipController
{
    public bool IsActive;
    public bool Request() => false;
    public void Reset() { }
    public void Tick() { }
}
public sealed class LineVoiceController
{
    public string Playing;
    public bool IsReplaying => Playing != null;
    public bool Replay(string key)
    {
        if (key == "missing")
            return false;
        Playing = key;
        return true;
    }
    public void StopReplay() => Playing = null;
}

namespace Ked.Samples.UI
{
    public sealed class BacklogRow
    {
        public sealed class Model
        {
            public string Speaker, Text;
            public bool CanJump, HasVoice, VoicePlaying, IsCurrent, ShowDivider;
        }
    }

    public sealed class BacklogPanel : UIBase
    {
        public event Action CloseClicked;
        public event Action<int> JumpClicked, VoiceClicked;
        public IReadOnlyList<BacklogRow.Model> Rows;
        public string Hint;
        public void SetHint(string hint) => Hint = hint;
        public void Present(IReadOnlyList<BacklogRow.Model> rows) => Rows = rows;
        public void ShowVoicePlaying(int index)
        {
            for (int i = 0; i < Rows.Count; i++)
                Rows[i].VoicePlaying = i == index;
        }
        public void Jump(int index) => JumpClicked?.Invoke(index);
        public void Voice(int index) => VoiceClicked?.Invoke(index);
        public void Close() => CloseClicked?.Invoke();
    }
}
