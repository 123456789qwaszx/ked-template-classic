using System;
using System.IO;
using UnityEngine;

public partial class ClassicBootstrap
{
    private LivePreviewServer _liveServer;
    private LivePreviewPump _livePreview;

    private void StartLivePreview()
    {
        if (!ReadsProjectFolder || _projectLock == null)
            return;

        try
        {
            _liveServer = new LivePreviewServer(Path.GetDirectoryName(_gameFolder));
            _livePreview = new LivePreviewPump(_liveServer, SeekLivePreview, ExitLivePreview);
#if KED_PREVIEW_CHECK
            _linePresentationFlow.TimePreviewApplied += CaptureAppliedPreview;
#endif
            _linePresentationFlow.TimePreviewApplied += _livePreview.Applied;
        }
        catch (Exception error)
        {
            StopLivePreview();
            Debug.LogWarning($"[실시간 미리 보기] 연결을 받지 못합니다. {error.Message}");
        }
    }

    private void StopLivePreview()
    {
#if KED_PREVIEW_CHECK
        if (_linePresentationFlow != null)
            _linePresentationFlow.TimePreviewApplied -= CaptureAppliedPreview;
#endif
        if (_livePreview != null)
            _linePresentationFlow.TimePreviewApplied -= _livePreview.Applied;
        _livePreview = null;
        _liveServer?.Dispose();
        _liveServer = null;
    }

    private void PumpLivePreview()
    {
        if (_livePreview == null || _progressionLauncher.IsTransitioning)
            return;

#if KED_PREVIEW_CHECK
        if (_capturingFrame) return;
#endif
        try { _livePreview.Tick(Time.realtimeSinceStartupAsDouble); }
        catch (Exception error) { Debug.LogException(error); }
    }

    private bool SeekLivePreview(LivePreviewServer.Request request, bool refresh)
    {
#if KED_PREVIEW_CHECK
        _checkRequest = request;
        _checkStart = Time.realtimeSinceStartupAsDouble;
        _checkReused = false;
#endif
        if (refresh)
        {
            ReloadProjectContent(out _, out _);
            _linePresentationFlow.InvalidateTimePreview();
        }

        _studio?.Display.Begin(null);
        return GoToLine(request.Line, "Story Tools", previewLine: true, atUs: request.AtUs);
    }

    private void ExitLivePreview()
    {
        if (_progressionLauncher.PreviewTimeUs.HasValue)
            _kedUI.Flow.ExitToTitle();
#if KED_PREVIEW_CHECK
        if (_captureIds != null)
            StartCoroutine(FinishPreviewCheck());
#endif
    }
}
