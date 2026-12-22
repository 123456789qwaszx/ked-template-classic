using System;

// 확정한 줄의 TMP 표시만 교체한다. 원고·재생본·회차·음성·백로그를 건드리지 않는다.
public partial class ClassicBootstrap
{
    private StudioConnection _studio;
    private TemplateLaunch _launch;
    private string _seekDisplay;
    private void AppliedSeek(string line, long time, bool partial) => _seekDisplay = line;
    private void RejectLaunch()
    {
        _studio?.Display.Reject();
        UnityEngine.Debug.LogError("[KED] 지원하지 않는 실행 요청입니다. Studio에서 게임을 다시 열어 주세요.");
    }
    private double _nextReading;
    private StageRigRegistry _observedStages;
    private readonly StudioSceneCapture _observedScene = new();

    private System.Collections.IEnumerator ObserveRenderedDialogue()
    {
        var end = new UnityEngine.WaitForEndOfFrame();
        while (_studio != null && !_studio.Closed)
        {
            yield return end;
            var line = _linePresentationFlow.StudioLine;
            if (_launch?.Intent == "seek" && _progressionLauncher.PreviewTimeUs.HasValue)
                _kedUI.Flow.DialogueRendered(_seekDisplay, null);
            else
                _kedUI.Flow.DialogueRendered(line, line?.LineText);
        }
    }

    private void LateUpdate()
    {
        if (_studio != null && !_studio.Closed) UpdateStudioDisplay();
    }

    private void UpdateStudioDisplay()
    {
        double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
        if (now < _nextReading) return;
        _nextReading = now + (_studio.Display.IsPackage ? 0.18 : 0.08);
        var launcher = _progressionLauncher;
        var ctx = _studio.Display.IsPackage ? _linePresentationFlow.StudioLine : _linePresentationFlow.DisplayedLine;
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
        if (_launch?.Intent == "studioHome" && _kedUI.Flow.HomeVisible)
            _studio.Display.Surface("home");
        else if (_launch?.Intent == "stand" && launcher.IsStandPreview && _linePresentationFlow.StandReady)
            _studio.Display.Surface("stand");
        else if (_launch?.Intent == "seek" && _seekDisplay != null && launcher.PreviewTimeUs.HasValue)
            _studio.Display.Observe(_seekDisplay, _launch.Story, _seekDisplay, true, false);
        else _studio.Display.Observe(ctx, story, ctx?.Line.Id, launcher.IsLinePreview, editable);
        if (_studio.Display.IsPackage)
        {
            var scene = _studio.Display.HasLine
                ? _observedScene.Capture(_presentation.Stage, _observedStages, audioSystem.Bgm,
                    _progressionLauncher.CurrentChapter,
                    _progressionDriver.CurrentState, _scripts)
                : null;
            _studio.Display.Report(scene, _kedUI.Flow.DialogueReport(!_studio.Display.HasLine ? null :
                launcher.PreviewTimeUs.HasValue ? (object)_seekDisplay : ctx));
        }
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
