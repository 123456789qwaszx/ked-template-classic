#if KED_PREVIEW_CHECK
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

// PlayerPackager.BuildPreviewCheck에서만 포함한다. 일반 Player의 통신 규약과 프레임 처리에는 관여하지 않는다.
public partial class SampleBootstrap
{
    private string _checkFolder;
    private HashSet<long> _captureIds;
    private readonly List<object> _frames = new();
    private readonly Dictionary<long, Color32[]> _reference = new();
    private LivePreviewServer.Request _checkRequest;
    private double _checkStart;
    private bool _checkReused;
    private bool _capturingFrame;
    private long _checkSession;

    private void PreparePreviewCheck()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-kedCheckRun");
        string id = index < 0 ? "manual" : Guid.ParseExact(args[index + 1], "N").ToString("N");
        _checkFolder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "checks", id);
        if (index >= 0)
            _captureIds = JsonConvert.DeserializeObject<HashSet<long>>(
                File.ReadAllText(Path.Combine(_checkFolder, "captures.json")));
    }

    private void CaptureAppliedPreview(string line, long atUs, bool partial)
    {
        var request = _checkRequest;
        if (_captureIds == null || request == null || line != request.Line || atUs != request.AtUs)
            return;

        _checkSession = request.Session;
        _checkRequest = null;
        _capturingFrame = true;
        StartCoroutine(ObserveEndOfFrame(request, partial, _checkStart));
    }

    private IEnumerator ObserveEndOfFrame(LivePreviewServer.Request request, bool partial, double start)
    {
        // 적용 통지 이후 실제 카메라와 UI가 그려질 때까지 기다린다. PNG 생성 비용은 측정에서 뺀다.
        yield return new WaitForEndOfFrame();
        double frameMs = (Time.realtimeSinceStartupAsDouble - start) * 1000;
        try
        {
            bool capture = _captureIds.Contains(request.Id);
            int different = -1, changedFromStart = -1;
            bool audio = audioSystem.Bgm.IsPlaying || audioSystem.Voice.IsPlaying;
            if (capture)
            {
                audio |= UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s => s.isPlaying);
                CaptureCheckImage(request, out different, out changedFromStart);
            }
            _frames.Add(new
            {
                id = request.Id, line = request.Line, atUs = request.AtUs, revision = request.Revision,
                frameNumber = Time.frameCount, frameMs, reused = _checkReused, partial, audio,
                glyphs = _dialogueBoxPresentation.LineTextTarget?.maxVisibleCharacters ?? -1,
                width = Screen.width, height = Screen.height, different, changedFromStart
            });
        }
        finally { _capturingFrame = false; }
    }

    private void CaptureCheckImage(LivePreviewServer.Request request, out int different, out int changedFromStart)
    {
        Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
        try
        {
            Color32[] pixels = image.GetPixels32();
            if (pixels.Length == 0 || image.width != Screen.width || image.height != Screen.height)
                throw new InvalidOperationException("화면 캡처 크기가 다릅니다.");
            File.WriteAllBytes(Path.Combine(_checkFolder, $"{request.Id}.png"), image.EncodeToPNG());

            different = -1;
            if (_reference.TryGetValue(request.AtUs, out Color32[] baseline))
                different = CountDifferences(pixels, baseline);
            else
                _reference.Add(request.AtUs, pixels);
            // TMP 글자만 늘어도 움직임 검사가 통과하지 않게 대사창이 있는 아래쪽 1/3을 뺀다.
            changedFromStart = CountDifferences(pixels, _reference[0], image.width * (image.height / 3));
        }
        finally { Destroy(image); }
    }

    private static int CountDifferences(Color32[] pixels, Color32[] baseline, int start = 0)
    {
        if (pixels.Length != baseline.Length)
            throw new InvalidOperationException("검사 중 창의 크기가 바뀌었습니다.");
        int count = 0;
        for (int i = start; i < pixels.Length; i++)
        {
            Color32 a = pixels[i], b = baseline[i];
            if (Math.Abs(a.r - b.r) > 2 || Math.Abs(a.g - b.g) > 2 || Math.Abs(a.b - b.b) > 2)
                count++;
        }
        return count;
    }

    private IEnumerator FinishPreviewCheck()
    {
        // cancel 응답을 쓴 뒤 검사 도구가 소켓을 닫을 때까지 기다린다.
        while (_capturingFrame || _progressionLauncher.IsTransitioning || _liveServer.IsConnected(_checkSession))
            yield return null;
        yield return new WaitForEndOfFrame();
        var result = new
        {
            unity = Application.unityVersion, platform = Application.platform.ToString(),
            graphics = SystemInfo.graphicsDeviceName, frames = _frames, problems = _notices.ProblemCount,
            previewActive = _progressionLauncher.PreviewTimeUs.HasValue, tweensActive = CommandTweens.HasActive
        };
        File.WriteAllText(Path.Combine(_checkFolder, "frames.json"), JsonConvert.SerializeObject(result));
        Application.Quit();
    }
}
#endif
