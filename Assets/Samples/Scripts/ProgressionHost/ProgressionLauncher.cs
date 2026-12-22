using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Ked.Progression;
using Ked.Progression.Save;
using UnityEngine;

// 진행 시작 자리
// - 새 게임 또는 복원 결정
// - Driver 호출(Chapter 진입)
// 진행·저장 예제의 재생 호스트이기도 하다 — 재생 단위는 챕터의 장면이다.
//
// 연출 기억은 문자열로만 다룬다. 저장에서 꺼낸 두 문자열(회차 백로그, 재개 지점)을
// PlaybackMemory.Restore에 넘기면 복원 장면을 열 때 연출이 알아서 그 줄까지 달린다.
public sealed class ProgressionLauncher : IPlaybackHost
{
    private readonly ProgressionDriver _driver;
    // 진행을 다시 읽으면 바꿔 든다(UseScenario).
    private ScenarioDefinition _scenarioDef;

    private readonly SaveCoordinator _saveCoordinator;

    private readonly PlaybackMemory _memory;

    // 에피소드 재생기 — 줄로 가기가 조건을 열어 두는 곳(StartAtAsync). 다른 길로 여는 회차는 모두 닫는다.
    private readonly EpisodeScriptRunner _episodes;

    private bool _isTransitioning;

    public ProgressionLauncher(
        ProgressionDriver driver,
        ScenarioDefinition scenarioDef,
        SaveCoordinator saveCoordinator,
        PlaybackMemory memory,
        EpisodeScriptRunner episodes)
    {
        _driver = driver;
        _scenarioDef = scenarioDef;
        _saveCoordinator = saveCoordinator;
        _memory = memory;
        _episodes = episodes;
    }

    public bool IsRunning => _driver.IsRunning;

    private enum PreviewKind { None, Stand, Line }
    private PreviewKind _preview;

    // 미리 보기에서는 저장하는 쪽(ProgressionSaveBridge · ActiveResumeSaveFlow ·
    // ManualSaveFlow)이 보고 아무것도 쓰지 않는다. 다른 길로 회차를 열면 내려간다.
    public bool IsPreview => _preview != PreviewKind.None;
    public bool IsStandPreview => _preview == PreviewKind.Stand;
    public bool IsLinePreview => _preview == PreviewKind.Line;
    public bool IsTransitioning => _isTransitioning;
    public long? PreviewTimeUs { get; private set; }
    public event Action<long?> PreviewTimeChanged;

    // 같은 줄에 멈춰 있으면 장면이나 저장 상태를 건드리지 않고 시각만 바꾼다.
    public bool TrySeekPreview(string lineId, long us, Func<string, long, bool> seek)
    {
        if (_isTransitioning || !IsRunning || !IsLinePreview || !PreviewTimeUs.HasValue ||
            us < 0 || string.IsNullOrWhiteSpace(lineId) || !seek(lineId, us))
            return false;

        PreviewTimeUs = us;
        return true;
    }

    private void SetPreview(PreviewKind kind, long? atUs = null)
    {
        _preview = kind;
        if (!PreviewTimeUs.HasValue && !atUs.HasValue)
            return;

        // 장면을 다시 여는 경로는 같은 시각이어도 앞 트윈과 복원 목록을 정리한다.
        PreviewTimeUs = atUs;
        PreviewTimeChanged?.Invoke(atUs);
    }

    // 진행 JSON을 다시 읽었을 때 새 시나리오로 바꿔 든다(플레이어의 다시 훑기 — docs/PLAN_player.md §5.2).
    // 돌고 있는 챕터는 옛 정의로 돈다 — 부른 쪽이 그 뒤에 장면을 다시 연다(StartAtAsync)거나 타이틀로 보낸다.
    public void UseScenario(ScenarioDefinition scenarioDef) => _scenarioDef = scenarioDef;

    public IReadOnlyList<CommittedChoice> PendingPath => _driver.PendingPath;

    // 마지막으로 연 챕터(새 회차든 이어하기든). 아직 아무것도 열지 않았으면 null.
    public ChapterDefinition CurrentChapter { get; private set; }
    
    public void StartNew()
    {
        if (_isTransitioning)
            return;

        _saveCoordinator.BeginNewPlaythrough();

        LaunchNewGame(_scenarioDef.StartChapter);
    }

    // 시나리오의 그 챕터를 새 회차로 처음부터 — 챕터 카드 화면(스토리 예제)이 부른다.
    // 챕터는 서로 독립이다: 스탯은 그 챕터의 초기값에서 시작한다.
    public void StartChapter(string chapterId)
    {
        if (_isTransitioning)
            return;

        if (!_scenarioDef.TryGetChapter(chapterId, out ChapterDefinition chapterDef))
        {
            Debug.LogError($"[진행] 챕터 '{chapterId}'가 시나리오 {_scenarioDef}에 없다.");
            return;
        }

        _saveCoordinator.BeginNewPlaythrough();

        LaunchNewGame(chapterDef);
    }
    
    public void Resume()
    {
        if (_isTransitioning)
            return;

        ResumePoint resume =
            _saveCoordinator.LoadActiveResumePoint();

        LaunchResume(resume);
    }

    public async Task TransitionAndResumeAsync(Action change)
    {
        if (_isTransitioning)
            return;

        _isTransitioning = true;

        try
        {
            await _driver.StopAsync();

            change();

            ResumePoint resume =
                _saveCoordinator.LoadActiveResumePoint();

            LaunchResume(resume);
        }
        finally
        {
            _isTransitioning = false;
        }
    }
    
    // 정해 준 자리에서 새 회차로 연다 — 줄로 가기 · 이야기 고르기(툴의 요청 — docs/PLAN_player.md §5.3).
    //   sceneRootEpisodeId  열 장면의 루트
    //   path                장면 루트에서 그 줄의 에피소드까지의 간선(장면 안). 루트에서 그냥 시작하면 null
    //   lineId              설 줄. null이면 장면의 처음부터 그냥 재생한다
    //   openEpisodes        조건을 묻지 않고 돌 에피소드 — 그 줄에 닿는 데 필요한 것(LineLocator). 없으면 null
    // 재생 중이면 먼저 멈춘다(불러오기와 같은 차례). 스탯은 챕터의 초기값이다 — 앞 장면의 선택은 모른다.
    // 줄까지 가는 길은 이어하기와 같다: 장면을 루트부터 열고, 진행 선택은 path로 자동 응답하고, 줄 시크가 그 줄에 세운다.
    // previewLine은 저장을 건드리지 않고 목표 줄의 앞 앵커부터 재생한다. 기존 line · story는 새 회차를 연다.
    // 열어 둔 것은 이 회차 동안 남는다(되감기가 장면을 다시 쌓아도 같은 줄에 선다) — 다른 길로 회차를 열면 닫힌다.
    public async Task StartAtAsync(
        ChapterDefinition chapterDef,
        string sceneRootEpisodeId,
        IReadOnlyList<ScenePathStep> path,
        string lineId,
        IReadOnlyCollection<string> openEpisodes = null,
        bool previewLine = false,
        long? atUs = null)
    {
        if (atUs.HasValue && (!previewLine || atUs.Value < 0))
            throw new ArgumentException("시각은 줄 미리 보기에서만 0 이상으로 지정한다.", nameof(atUs));

        if (previewLine && string.IsNullOrWhiteSpace(lineId))
            throw new ArgumentException("미리 볼 줄 ID가 필요하다.", nameof(lineId));

        if (_isTransitioning)
            return;

        _isTransitioning = true;

        try
        {
            await _driver.StopAsync();

            if (!previewLine)
                _saveCoordinator.BeginNewPlaythrough();

            SetPreview(previewLine ? PreviewKind.Line : PreviewKind.None, atUs);
            CurrentChapter = chapterDef;

            // 저장된 스탯이 없다 — 모두 초기값으로 서고, 자리는 그 장면의 루트다.
            ChapterState entryState =
                ChapterState.Restore(chapterDef, sceneRootEpisodeId, new Dictionary<string, int>());

            if (lineId == null)
                _memory.Forget();
            else
                _memory.StartAt(lineId, playPrelude: previewLine);

            _episodes.OpenConditions(openEpisodes);

            _driver.Start(
                chapterDef,
                entryState,
                restorePath: path);
        }
        finally
        {
            _isTransitioning = false;
        }
    }

    // 저장하지 않는 미리 보기 회차를 연다 — 세워 보기(플레이어의 요청 — docs/PLAN_player.md §5.3).
    // 챕터는 부르는 쪽이 메모리에서 지은 장면 하나다(시나리오에 없다). 재생 중이면 먼저 멈춘다.
    // 회차를 새로 세우지 않고(BeginNewPlaythrough를 부르지 않는다) 저장하는 쪽은 IsPreview를 보고 쓰지 않는다 —
    // 이어하기 저장 · 슬롯은 세워 보기 앞의 그대로다. 되감기 · 지금 줄 다시 틀기는 여느 회차처럼 돈다(이 챕터를 다시 연다).
    public async Task StartPreviewAsync(ChapterDefinition chapterDef)
    {
        if (_isTransitioning)
            return;

        _isTransitioning = true;

        try
        {
            await _driver.StopAsync();

            SetPreview(PreviewKind.Stand);
            CurrentChapter = chapterDef;

            _memory.Forget();
            _episodes.OpenConditions(null);

            _driver.Start(
                chapterDef,
                chapterDef.CreateEntryState(),
                restorePath: null);
        }
        finally
        {
            _isTransitioning = false;
        }
    }

    // 이야기를 닫는다(타이틀로) — 읽어 쥐고 있던 그림 · 소리도 이때 놓는다(ProjectPictures · ProjectSounds — 다음 이야기는 필요한 것만 다시 읽는다).
    // 아직 흐르던 배경 음악은 소리를 놓으며 그친다.
    public async Task ExitAsync()
    {
        if (_isTransitioning)
            return;

        _isTransitioning = true;

        try
        {
            await _driver.StopAsync();

            SetPreview(PreviewKind.None);

            ProjectPictures.ReleaseAll();
            ProjectSounds.ReleaseAll();
        }
        finally
        {
            _isTransitioning = false;
        }
    }
    
    public Task RequestReplayAsync()
    {
        return _driver.RequestReplayAsync();
    }
    
    
    private void LaunchNewGame(ChapterDefinition chapterDef)
    {
        SetPreview(PreviewKind.None);
        CurrentChapter = chapterDef;

        ChapterState chapterState =
            chapterDef.CreateEntryState();

        _memory.Forget();

        // 평소의 회차 — 줄로 가기가 열어 둔 조건이 있었으면 닫는다.
        _episodes.OpenConditions(null);

        _driver.Start(
            chapterDef,
            chapterState,
            restorePath: null);
    }
    
    private void LaunchResume(ResumePoint resume)
    {
        if (!TryResolveResumeChapter(resume, out ChapterDefinition chapterDef))
        {
            _saveCoordinator.BeginNewPlaythrough();
            LaunchNewGame(_scenarioDef.StartChapter);
            return;
        }

        ChapterState chapterState =
            ChapterState.Restore(chapterDef, resume.EpisodeId, resume.Stats);

        // 저장된 연출 기억으로 되돌린다. 깨져 있으면 저장 파일 손상과 같은 뜻이다 — 새로 시작한다.
        // 재생 계획이 없으면(장면 루트 이어하기) 재개 지점도 없다. 계획이 있는데 비어 있으면 깨진 것이다.
        string resumePoint = resume.LoadPlan == null
            ? null
            : resume.LoadPlan.HostState ?? "";

        try
        {
            _memory.Restore(resume.HostState, resumePoint);
        }
        catch (InvalidDataException error)
        {
            Debug.LogWarning($"[진행] 저장된 연출 상태를 읽지 못했다. 새로 시작. — {error.Message}");
            _saveCoordinator.BeginNewPlaythrough();
            LaunchNewGame(_scenarioDef.StartChapter);
            return;
        }

        SetPreview(PreviewKind.None);
        CurrentChapter = chapterDef;

        // 평소의 회차 — 줄로 가기가 열어 둔 조건이 있었으면 닫는다.
        _episodes.OpenConditions(null);

        _driver.Start(
            chapterDef,
            chapterState,
            restorePath: ToScenePath(resume.LoadPlan));
    }
    
    private bool TryResolveResumeChapter(
        ResumePoint resume,
        out ChapterDefinition savedChapter)
    {
        savedChapter = null;

        if (resume == null)
            return false;

        if (resume.ChapterCompleted)
        {
            Debug.Log($"[진행] 완료된 챕터의 세이브({resume.ChapterId}). 새로 시작.");
            return false;
        }

        if (!_scenarioDef.TryGetChapter(resume.ChapterId, out savedChapter)
            || !savedChapter.TryGetNode(resume.EpisodeId, out _))
        {
            Debug.LogWarning($"[진행] 저장 지점 {resume.ChapterId}/{resume.EpisodeId}가 현재 콘텐츠에 없다. 새로 시작.");
            return false;
        }

        if (!savedChapter.IsSceneRoot(resume.EpisodeId))
        {
            Debug.LogWarning($"[진행] 저장 지점 {resume.ChapterId}/{resume.EpisodeId}가 장면 중간(구형식 세이브). 새로 시작.");
            return false;
        }

        return true;
    }
    
    // 저장된 Scene 경로를 Progression의 복원 경로로 변환한다.
    // - empty: Scene root 복원
    // - non-empty: Scene root부터 저장 위치까지 다시 소비할 선택 경로
    private static IReadOnlyList<ScenePathStep> ToScenePath(SavedLoadPlan plan)
    {
        if (plan == null)
            return null;

        var path = new List<ScenePathStep>(plan.Path.Count);

        for (int i = 0; i < plan.Path.Count; i++)
        {
            path.Add(
                new ScenePathStep(
                    plan.Path[i].FromEpisodeId,
                    plan.Path[i].OptionIndex));
        }

        return path;
    }
}
