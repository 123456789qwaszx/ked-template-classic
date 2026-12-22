using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using Ked.Progression;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 요청 — 바깥(툴 · 런처)이 플레이어에게 "이 줄로 가라"고 말하는 길(docs/PLAN_player.md §5.1 · §5.3).
//
//   켤 때      명령줄의 --line <줄 ID> · --story <이야기>            → FollowStartRequest(Start에서 한 번)
//              명령줄의 --preview-line <줄 ID> [--trace-line]    줄 미리 보기. --trace-line이면 실행 시각도 남긴다.
//              명령줄의 --stand <인물[:옷[:표정]]> [--background <배경>] [--beside <인물[:옷[:표정]]>]
//   켜진 뒤    요청 파일 <프로젝트>/player-request.json              → TryFollowRequestFile(살피기가 0.5초마다)
//                { "line": "line:g020_evl1" }   그 줄로 간다
//                { "previewLine": "line:g020_evl1" }   저장을 바꾸지 않고 앞 앵커부터 미리 본다
//                { "story": "leafia" }          그 이야기(game/story/<이야기>)의 첫 챕터를 처음부터 튼다 — line이 없을 때만 본다
//                { "stand": { "character": "maru", "outfit": "a", "expression": "01",
//                             "background": "dune_day", "beside": { "character": "dain" } } }
//                                               세워 보기 — 있으면 line · story를 보지 않는다(아래 "세워 보기")
//
//   명령줄과 요청 파일은 같은 뜻이고 같은 함수(FollowRequest · FollowStand)로 들어간다. 요청 파일의 꼴은 PlayerRequestFile이 읽는다.
//   요청 파일은 읽기만 한다 — 지우거나 고치지 않는다. 툴은 같은 줄을 다시 보려면 파일을 다시 쓰면 된다(고친 시각을 본다).
//   켤 때 이미 있던 요청 파일은 따르지 않는다 — 어제의 요청으로 시작하지 않는다.
//   결과(갔다 · 그런 줄이 없다)는 로그로 낸다 — 기록 파일(player.log)에 남고, 못 간 것은 화면의 알림에도 뜬다.
//
//   같은 줄의 시각만 바뀌면 정지 화면에서 그 줄을 다시 그린다. 그 밖에는 그 줄이 든 장면을 열고, 장면 루트부터 빠르게 쌓아 그 줄에 선다 — 불러오기 · 되감기와 같은 길이다
//   (LineLocator가 자리를 찾고 → KedUIFlow.GoTo → ProgressionLauncher.StartAtAsync).
//   line은 새 회차로 열어 이어하기 저장을 덮는다. previewLine은 저장하지 않는다. 둘 다 챕터의 초기 스탯으로 시작한다.
//
//   그 줄이 조건이 붙은 에피소드(분기 카드) 안이면, 닿는 데 필요한 조건만 맞은 것으로 치고 연다
//   (LinePlace.ConditionedEpisodes → EpisodeScriptRunner.OpenConditions). 스탯은 지어내지 않는다 — 초기값 그대로다.
//   그래서 그 줄에는 언제나 서지만, 그 뒤의 다른 조건 · 선택지의 잠김은 초기값의 스탯으로 판정된다.
public partial class ClassicBootstrap
{
    private const string RequestTag = "[요청]";

    private const string LineArgument = "--line";
    private const string PreviewLineArgument = "--preview-line";
    private const string TraceLineArgument = "--trace-line";
    private string _tracedPreviewLineId;
    private const string StoryArgument = "--story";
    private const string StandArgument = "--stand";
    private const string BackgroundArgument = "--background";
    private const string BesideArgument = "--beside";
    private const string RequestFileName = "player-request.json";

    // 요청 파일의 자리 — 프로젝트 폴더 바로 아래(기록 파일 곁). game/ 안이 아니다 — 그곳은 Git에 올리는 자리다.
    private string RequestFilePath() => Path.Combine(Path.GetDirectoryName(_gameFolder), RequestFileName);

    // 명령줄의 재생 요청. 타이틀을 띄운 바로 뒤에 한 번 본다 — 있으면 그리로 간다.
    private void FollowStartRequest()
    {
        // 값이 없는 --preview-line도 먼저 잡는다. 다른 옵션을 따라 새 회차를 시작하면 안 된다.
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, PreviewLineArgument);
        bool trace = Array.IndexOf(args, TraceLineArgument) >= 0;
        if (!PlayerRequestFile.TryReadTimeArgument(args, out long? atUs)
            || (atUs.HasValue && (index < 0 || trace)))
        {
            Debug.LogError($"{RequestTag} --at-us는 --preview-line과 함께 0 이상의 정수로 지정한다. --trace-line과 함께 쓸 수 없다.");
            return;
        }
        if (trace && index < 0)
        {
            Debug.LogError($"{RequestTag} {TraceLineArgument}는 {PreviewLineArgument}와 함께 지정한다.");
            return;
        }
        if (index >= 0)
        {
            string preview = index + 1 < args.Length ? args[index + 1].Trim() : "";
            if (preview.Length == 0 || preview.StartsWith("--", StringComparison.Ordinal)
                || Array.LastIndexOf(args, PreviewLineArgument) != index
                || Array.Exists(args, arg => arg == LineArgument || arg == StoryArgument || arg == StandArgument
                    || arg == BackgroundArgument || arg == BesideArgument))
                Debug.LogError($"{RequestTag} {PreviewLineArgument}는 줄 ID 하나를 지정하고 다른 재생 요청과 함께 쓰지 않는다.");
            else if (!GoToLine(preview, "명령줄", previewLine: true, trace: trace, atUs: atUs))
                _studio?.Display.Reject();
            return;
        }

        string line = ReadCommandLineArgument(LineArgument);
        string story = ReadCommandLineArgument(StoryArgument);

        if (StandRequest.TryParseArguments(
                ReadCommandLineArgument(StandArgument),
                ReadCommandLineArgument(BackgroundArgument),
                ReadCommandLineArgument(BesideArgument),
                out StandRequest stand,
                out string problem))
        {
            if (!string.IsNullOrEmpty(line) || !string.IsNullOrEmpty(story))
                Debug.LogWarning($"{RequestTag} 명령줄 — {StandArgument}가 있어 {LineArgument} · {StoryArgument}는 보지 않는다.");

            if (!FollowStand(stand, "명령줄")) _studio?.Display.Reject();
            return;
        }

        if (problem != null)
        {
            _studio?.Display.Reject();
            Debug.LogError($"{RequestTag} 세워 보기 — 명령줄: {problem}");
            return;
        }

        if (string.IsNullOrEmpty(line) && string.IsNullOrEmpty(story))
            return;

        if (!FollowRequest(line, story, "명령줄")) _studio?.Display.Reject();
    }

    // 켤 때 이미 있는 요청 파일은 본 것으로 친다 — 그 뒤에 새로 쓰인 것만 따른다.
    private void IgnoreRequestFileAsOfNow()
    {
        string path = RequestFilePath();

        if (File.Exists(path))
        {
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
            if (_launch == null) return;
            try
            {
                if (PlayerRequestFile.TryRead(File.ReadAllText(path), out var old, out _))
                    _launch.First(old.StudioRequest);
            }
            catch (IOException e) { Debug.LogWarning(e.Message); }
        }
    }

    // 요청 파일이 새로 쓰였으면 따른다. 그리로 가기 시작했으면 true.
    private bool TryFollowRequestFile()
    {
        string path = RequestFilePath();

        // 전환 중에는 파일 시각을 소비하지 않는다. 다음 살피기에서 가장 최근 요청을 읽는다.
        if (_progressionLauncher == null || _progressionLauncher.IsTransitioning || !HasGameFileChanged(path))
            return false;

        string text;

        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            // 툴이 쓰는 도중이다 — 적어 둔 시각을 지워 다음 살피기가 다시 읽게 한다.
            _gameFileWriteTimes.Remove(path);
            Debug.LogWarning($"{RequestTag} {RequestFileName}을 열지 못했다 — 다시 읽어 본다. ({error.Message})");
            return false;
        }

        if (!PlayerRequestFile.TryRead(text, out PlayerRequestFile request, out string problem))
        {
            if (_launch != null && _studio != null)
            {
                try
                {
                    var id = (string)JObject.Parse(text)["studioRequest"];
                    if (_launch.First(id))
                    {
                        _studio.Display.Begin(id);
                        _studio.Display.Reject();
                    }
                }
                catch (Newtonsoft.Json.JsonException) { }
            }
            Debug.LogError($"{RequestTag} {RequestFileName}을 읽지 못했다 — {problem}");
            return false;
        }

        // 독립 도구의 요청은 Studio가 보낸 요청의 결과가 될 수 없다.
        if (_launch != null)
        {
            if (_studio == null || _studio.Closed || !_launch.First(request.StudioRequest)) return false;
            _studio.Display.Begin(request.StudioRequest);
            _seekDisplay = null;
            if (!_launch.Accept(request))
            {
                RejectLaunch();
                return false;
            }
        }
        else
        {
            if (request.KedLaunch != null) return false;
            _studio?.Display.Begin(request.StudioRequest);
        }
        _liveServer?.Disconnect();
        _livePreview?.Release();
        bool accepted = request.PreviewLine != null
            ? GoToLine(request.PreviewLine, RequestFileName, previewLine: true, trace: request.Trace, atUs: request.AtUs)
            : request.Stand != null
                ? FollowStand(request.Stand, RequestFileName)
                : FollowRequest(request.Line, request.Story, RequestFileName);
        if (!accepted) _studio?.Display.Reject();
        return accepted;
    }

    // 요청 하나를 따른다 — 줄이 있으면 그 줄로, 없고 이야기가 있으면 그 이야기의 첫 챕터로. 가기 시작했으면 true.
    // from은 요청이 온 곳(명령줄 · 요청 파일) — 알릴 때 쓴다.
    private bool FollowRequest(string line, string story, string from)
    {
        if (!string.IsNullOrWhiteSpace(line))
            return GoToLine(line.Trim(), from);

        if (!string.IsNullOrWhiteSpace(story))
            return GoToStory(story.Trim(), from);

        Debug.LogError($"{RequestTag} {from} — line도 story도 비어 있다.");
        return false;
    }

    private LinePlaybackTrace BeginPreviewTrace(string lineId)
    {
        if (_tracedPreviewLineId == null || lineId != _tracedPreviewLineId || !ReadsProjectFolder
            || !_progressionLauncher.IsLinePreview || !_rollbackHistory.GetCurrentPoint(out RollbackPoint point)
            || point.lineId != lineId)
            return null;

        return new LinePlaybackTrace(_presentation.Clock, lineId, point.occurrence, WritePreviewTrace);
    }

    private void WritePreviewTrace(LinePlaybackTrace.Report report)
    {
        try
        {
            PlayerTraceFile.Write(Path.GetDirectoryName(_gameFolder), report);
            long readyUs = report.events[report.events.Count - 1].atUs;
            Debug.Log($"{RequestTag} '{report.lineId}'의 줄 준비까지 {readyUs / 1000000d:F3}초. " +
                $"실행 기록 {PlayerTraceFile.Name} ({report.traceId})");
        }
        catch (Exception error)
        {
            // 진단 파일을 쓸 수 없어도 줄 표시와 다음 입력은 계속 처리한다.
            Debug.LogWarning($"{RequestTag} {PlayerTraceFile.Name}을 쓰지 못했다. ({error.Message})");
        }
    }

    private bool GoToLine(string lineId, string from, bool previewLine = false, bool trace = false, long? atUs = null)
    {
        // 줄 ID는 .yarn의 #line: 값 그대로다("line:"까지). "line:"을 빼고 준 것도 받는다.
        if (!_scripts.TryFindLine(lineId, out _) && _scripts.TryFindLine("line:" + lineId, out _))
            lineId = "line:" + lineId;

        if (previewLine && !trace && atUs is long us &&
            _kedUI.Flow.TrySeekPreview(lineId, us, _linePresentationFlow.TrySeekPreview))
        {
#if KED_PREVIEW_CHECK
            _checkReused = true;
#endif
            if (_livePreview?.Pending != true)
                Debug.Log($"[시각 미리 보기] {lineId} {us}us (줄 재사용)");
            return true;
        }

        if (!LineLocator.TryFind(_scenarioDef, _scripts, lineId, out LinePlace place, out string why))
        {
            Debug.LogError($"{RequestTag} {from} — 줄 '{lineId}'로 가지 못했다: {why}.");
            return false;
        }

        // 닿는 길에 조건이 붙은 에피소드가 있으면 그것만 연다 — 조용히 넘기지 않고 무엇을 열었는지 남긴다.
        List<string> openEpisodes = new();
        List<string> openedConditions = new();

        foreach (EpisodeScript episode in place.ConditionedEpisodes)
        {
            openEpisodes.Add(episode.Name);
            openedConditions.Add($"{episode.Name} <<if {episode.Condition}>>");
        }

        if (openEpisodes.Count > 0)
        {
            Debug.Log(
                $"{RequestTag} 줄 '{lineId}'는 조건이 붙은 에피소드 안이다 — 미리 보기라 그 조건을 맞은 것으로 치고 연다" +
                $"(스탯은 챕터의 초기값 그대로다): {string.Join(" · ", openedConditions)}");
        }

        Debug.Log(
            $"{RequestTag} {from} — 줄 '{lineId}'로 간다 {(previewLine ? "[미리 보기]" : "[새 회차]")} " +
            $"(챕터 {place.Chapter.ChapterId} · 장면의 루트 {place.SceneRootEpisodeId} · 간선 {place.Path.Count}개).");

        _tracedPreviewLineId = previewLine && trace ? lineId : null;
        _kedUI.Flow.GoTo(place.Chapter, place.SceneRootEpisodeId, place.Path, lineId, openEpisodes, previewLine, atUs);
        return true;
    }

    private bool GoToStory(string story, string from)
    {
        if (!ReadsProjectFolder)
        {
            Debug.LogError($"{RequestTag} {from} — 이야기('{story}')는 프로젝트 폴더를 읽을 때만 고를 수 있다.");
            return false;
        }

        ChapterDefinition chapter = FirstChapterOfStory(story);

        if (chapter == null)
        {
            Debug.LogError(
                $"{RequestTag} {from} — 이야기 '{story}'의 챕터가 없다. " +
                $"{GameFolderName}/{StoryFolderName}/{story}/ 에 *{ProgressionFileSuffix}이 있어야 한다.");
            return false;
        }

        Debug.Log($"{RequestTag} {from} — 이야기 '{story}'의 첫 챕터 {chapter.ChapterId}를 처음부터 튼다.");

        _kedUI.Flow.GoTo(chapter, chapter.StartEpisodeId, path: null, lineId: null);
        return true;
    }

    // 그 이야기 폴더의 챕터 가운데 카드 순서(ChapterId 순)로 첫째. 없으면 null.
    private ChapterDefinition FirstChapterOfStory(string story)
    {
        foreach (ChapterDefinition chapter in _scenarioDef.Chapters)
        {
            if (_storyOfChapterId.TryGetValue(chapter.ChapterId, out string owner) &&
                string.Equals(owner, story, StringComparison.OrdinalIgnoreCase))
            {
                return chapter;
            }
        }

        return null;
    }
}

// ── 세워 보기 ────────────────────────────────────────────────────────
// 대본의 줄 없이 인물을 배경 앞에 세운다 — 재료를 맞추는 툴(Story Assets)이 인물의 배율 · 자리를 고치며 본다(docs/PLAN_player.md §5.3).
//
//   ① 이름을 프로젝트의 그림과 맞춘다(StandRequest.TryResolve — 대본과 같은 규칙). 못 맞추면 알리고 무대를 그대로 둔다.
//   ② 장면 하나짜리 짧은 대본을 짓는다(StandScript — bg_spawn · slot · cast · place) — 대본 목록에 한 파일로 싣는다.
//   ③ 그 대본을 부르는 챕터 하나를 지어 저장하지 않는 미리 보기 회차로 튼다(KedUIFlow.Stand → ProgressionLauncher.StartPreviewAsync).
//      이어하기 저장 · 슬롯을 덮지 않는다 — 세워 보기는 회차가 아니다.
//
//   세워 둔 동안에도 살피기(WatchProjectFolder)는 돈다 — 인물 파일 · 그림이 바뀌면 지금 줄을 다시 트는 것으로 다시 선다.
//   대본 목록을 처음부터 다시 세울 때(파일이 생기거나 없어졌을 때)는 세워 보기의 대본을 다시 싣는다(KeepStandScript).
//   다음 요청(line · story · 또 stand)이 오면 그것을 따른다. 타이틀로는 메뉴의 [타이틀로]로, 줄을 넘기면 끝 카드가 뜬다.
public partial class ClassicBootstrap
{
    // 지금 세워 둔 것의 대본 — 대본 목록을 다시 세운 뒤에 다시 싣는다. 아직 세운 적이 없으면 null.
    private string _standSource;

    private bool FollowStand(StandRequest stand, string from)
    {
        if (!ReadsProjectFolder)
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: 프로젝트 폴더를 읽을 때만 세울 수 있다(그림은 프로젝트의 assets/에 있다).");
            return false;
        }

        if (!stand.TryResolve(ProjectPictures.Files, out StandRequest resolved, out string problem))
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: {problem} 무대는 그대로 둔다.");
            return false;
        }

        string source = StandScript.Build(resolved);

        if (!TryLoadStandScript(source, out problem))
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: 대본을 짓지 못했다 — {problem}");
            return false;
        }

        ChapterDefinition chapter = StandChapter();

        if (chapter == null)
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: 챕터를 짓지 못했다(위 진단을 볼 것).");
            return false;
        }

        _standSource = source;

        Debug.Log($"{RequestTag} {from} — 세워 본다: {resolved.Describe()}. 저장하지 않는다.");

        _kedUI.Flow.Stand(chapter);
        return true;
    }

    // 세워 보기의 대본을 대본 목록에 한 파일(StandScript.File)로 싣는다 — 있던 것은 바꾼다.
    private bool TryLoadStandScript(string source, out string problem)
    {
        List<string> unbaked = new();
        List<string> notes = new();
        DialogueScriptAsset script = DialogueScriptAsset.FromSource(StandScript.File, source, unbaked, notes);

        try
        {
            List<string> problems = new(unbaked);

            if (problems.Count == 0)
                _scripts.Replace(script, problems);

            problem = problems.Count == 0 ? null : string.Join("\n  ", problems);
            return problems.Count == 0;
        }
        finally
        {
            // 대본 목록은 에셋에서 글을 꺼내 쥔다 — 넘기고 난 에셋은 치운다.
            Destroy(script);
        }
    }

    // 대본 목록을 처음부터 다시 세운 뒤 — 세워 둔 것이 있으면 그 대본을 다시 싣는다(지금 줄을 다시 틀 때 그 에피소드를 찾는다).
    private void KeepStandScript()
    {
        if (_standSource != null && !TryLoadStandScript(_standSource, out string problem))
            Debug.LogError($"{RequestTag} 세워 보기의 대본을 다시 싣지 못했다 — {problem}");
    }

    // 세워 보기의 챕터 — 장면 하나 · 에피소드 하나 · 넘어갈 곳 없음(줄을 넘기면 챕터가 끝난다). 진행 JSON과 같은 길로 싣는다.
    private static ChapterDefinition StandChapter()
    {
        JObject node = new()
        {
            ["EpisodeId"] = StandScript.EpisodeName,
            ["Title"] = "세워 보기",
            ["IndexText"] = "",
            ["DialogueEntryId"] = StandScript.EpisodeName,
            ["VisibleConditions"] = new JArray(),
            ["UnlockConditions"] = new JArray(),
            ["NextOptions"] = new JArray(),
            ["EventKey"] = "",
            ["SceneId"] = "stand",
        };

        JObject chapter = new()
        {
            ["ChapterId"] = StandScript.EpisodeName,
            ["DisplayName"] = "세워 보기",
            ["StartEpisodeId"] = StandScript.EpisodeName,
            ["Stats"] = new JArray(),
            ["Nodes"] = new JArray(node),
        };

        ScenarioDefinition scenario = ProgressionContentLoader.LoadChapters(
            new[] { new ChapterSource("세워 보기", chapter.ToString()) }, "stand", "세워 보기");

        return scenario == null || scenario.Chapters.Count == 0 ? null : scenario.Chapters[0];
    }
}
