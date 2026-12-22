using System;

// 확정한 줄의 TMP 표시만 교체한다. 원고·재생본·회차·음성·백로그를 건드리지 않는다.
public partial class SampleBootstrap
{
    private StudioConnection _studio;
    private double _nextReading;

    private void UpdateStudioDisplay()
    {
        double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
        if (now < _nextReading) return;
        _nextReading = now + 0.08;
        var launcher = _progressionLauncher;
        var ctx = _linePresentationFlow.DisplayedLine;
        string story = null;
        if (!launcher.IsRunning || launcher.IsTransitioning || launcher.IsStandPreview ||
            launcher.PreviewTimeUs.HasValue || launcher.CurrentChapter == null ||
            !_storyOfChapterId.TryGetValue(launcher.CurrentChapter.ChapterId, out story) ||
            ctx == null || !ctx.Run.IsValid || ctx.IsAbandoned?.Invoke() == true || !ctx.Line.HasAuthoredId)
            ctx = null;

        // 메신저와 화자를 본문에 쌓는 표면은 기존 레이아웃을 지킨다.
        bool editable = ctx != null && _linePresentationFlow.CanReplaceBody &&
                        ctx.LineText != null && ctx.LineText.isActiveAndEnabled &&
                        ctx.Text == ctx.Line.Body && !string.IsNullOrWhiteSpace(ctx.Text);
        _studio.Display.Observe(ctx, story, ctx?.Line.Id, launcher.IsLinePreview, editable);
        _studio.Tick(body =>
        {
            if (!editable || !ReferenceEquals(ctx, _linePresentationFlow.DisplayedLine) || !ctx.Run.IsValid)
                return false;
            var text = ctx.LineText;
            text.SetText(body);
            text.maxVisibleCharacters = int.MaxValue;
            text.ForceMeshUpdate();
            return text.text == body;
        });
    }
}
