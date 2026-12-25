using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using Ked.Progression;
using Newtonsoft.Json.Linq;
using UnityEngine;

public partial class ClassicBootstrap
{
    private const string RequestTag = "[요청]";

    private const string RequestFileName = "player-request.json";
    private string RequestFilePath() => Path.Combine(_launch.StudioFolder, RequestFileName);

    private bool FollowLaunch()
    {
        _seekDisplay = null;
        if (_launch.Intent == "previewStart")
        {
            _kedUI.Flow.Preview(_scenarioDef.StartChapter, false);
            return true;
        }
        if (_launch.Intent == "stand") return FollowStand(_launch.Stand, _launch.Intent);
        return GoToLine(_launch.PreviewLine, _launch.Intent, previewLine: true, atUs: _launch.AtUs);
    }

    // 켤 때 이미 있는 요청 파일은 본 것으로 친다 — 그 뒤에 새로 쓰인 것만 따른다.
    private void IgnoreRequestFileAsOfNow()
    {
        string path = RequestFilePath();

        if (File.Exists(path))
        {
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
        }
    }

    // 요청 파일이 새로 쓰였으면 따른다. 그리로 가기 시작했으면 true.
    private bool TryFollowRequestFile()
    {
        if (_studio == null || _studio.Closed) return false;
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
            try { RejectRequest(JObject.Parse(text)["studioRequest"]?.ToString()); }
            catch (Newtonsoft.Json.JsonException) { }
            catch (ArgumentException) { }
            Debug.LogError($"{RequestTag} {problem}");
            return false;
        }
        if (!_launch.Accept(request))
        {
            RejectRequest(request.StudioRequest);
            Debug.LogWarning($"{RequestTag} 거부된 요청입니다.");
            return false;
        }
        _studio.Display.Begin(request.StudioRequest);
        if (FollowLaunch()) return true;
        RejectLaunch();
        return false;
    }

    private void RejectRequest(string id)
    {
        if (!Guid.TryParseExact(id, "N", out var value) || value == Guid.Empty || value.ToString("N") != id) return;
        _studio.Display.Begin(id);
        _studio.Display.Reject();
    }

    private bool GoToLine(string lineId, string from, bool previewLine = false, long? atUs = null)
    {
        if (previewLine && atUs is long us &&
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

        _kedUI.Flow.GoTo(place.Chapter, place.SceneRootEpisodeId, place.Path, lineId, openEpisodes, previewLine, atUs);
        return true;
    }

}

// ── 세워 보기 ────────────────────────────────────────────────────────
// 대본의 줄 없이 인물을 배경 앞에 세운다 — 재료를 맞추는 툴(Story Assets)이 인물의 배율 · 자리를 고치며 본다(docs/PLAN_player.md §5.3).
//
//   ① 이름을 프로젝트의 그림과 맞춘다(StandRequest.TryResolve — 대본과 같은 규칙). 못 맞추면 알리고 무대를 그대로 둔다.
//   ② 장면 하나짜리 짧은 대본을 짓는다(StandScript — bg_spawn · slot · cast · place) — 대본 목록에 한 파일로 싣는다.
//   ③ 그 대본을 부르는 챕터 하나를 지어 저장하지 않는 미리 보기 회차로 튼다(KedUIFlow.Preview → ProgressionLauncher.StartPreviewAsync).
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

        _kedUI.Flow.Preview(chapter, true);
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
