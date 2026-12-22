using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

// 연출 런타임 조립 — 무대 · 명령 · 대본 · 대사 표시 · 재생 제어를 잇는다(옛 VNAppBootstrap.Awake의 연출 쪽).
// 진행 · 저장을 모른다. 결과(PresentationRuntime)에 재생 호스트를 붙이면 돈다(Awake → InstallProgression).
public partial class SampleBootstrap
{
    // 본 무대 하나만 미리 세운다(샷이 움직인다 — 대본에서 무대를 생략하면 여기다).
    // 덮는 화면(컷인 · 인서트 · 팝업)은 대본이 부른 이름으로 그때 서고 장면이 끝나면 사라진다 — 옛 대본의 stage01 · stage02도 이름일 뿐이다
    // (docs/PLAN_overlay-screens.md).
    private const string MainStageKey = StageRoles.MainStageKey;
    
    /// <summary>대본 번들 폴더(Assets/Dialogue — 저작 툴이 내는 자리). 모션(motions.json)도 대본 곁에 산다.</summary>
    private static string DialogueFolder =>
        System.IO.Path.Combine(Application.dataPath, "Dialogue");

    private MotionLibrary _motions = MotionLibrary.Empty;
    private EmojiLibrary _emojis = EmojiLibrary.Empty;

    // 모션 · 이모지 목록을 받아 쥐는 곳 — 에디터 재생 중 파일이 바뀌면 여기에 새 목록을 넘긴다(아래 "작가 자산 다시 읽기").
    private StageCommandBridge _commandBridge;
    private EmojiRigCommandFactory _emojiFactory;
    private StageEquivalenceHarness _equivalenceHarness;

    // 이모지의 재생 — 줄을 넘어 이어지므로 커맨드가 아니라 시스템이 든다. Update에서 시간을 넘긴다.
    private EmojiPlaybackSystem _emojiPlayback;

    private readonly PlaybackRuntimeState _playbackState = new();

    // 재생의 시계 — 느린 배속이 늦추는 배율 하나. 연출의 트윈 · 글 · 줄의 간격 · 이모지가 이것을 따른다(docs/PLAN_playback-clock.md).
    private readonly PlaybackClock _playbackClock = new();

    private readonly RollbackHistory _rollbackHistory = new();
    private readonly SeekState _seekState = new();
    private LineDisplayState _lineDisplayState;

    private readonly PresentationStage _presentationStage = new();
    private readonly DialogueSurfaceState _dialogueSurfaceState = new();
    private readonly BacklogRecorder _backlogRecorder = new();

    private readonly DialogueAdvanceDispatcher _dialogueAdvanceDispatcher = new();
    private readonly EpisodeSkipController _episodeSkipController = new();

    private StageRigRegistry _stageRigs;
    private StageFrameRegistry _stageFrames;
    private PortraitStudio _portraitStudio;
    private PresentationShotResponseSystem _presentationResponseRig;
    private RigDimSystem _rigDim;
    private CharacterRigCommandFactory _charRigFactory;
    private ScreenEffectRig _screenEffectRig;

    private PresentationScopeSession _presentationScopeSession;
    private PlaybackFeatureController _playbackFeatureController;
    private LinePresentationFlow _linePresentationFlow;
    private LineVoiceController _lineVoice;
    private SceneBgmController _sceneBgm;
    private DialogueBoxPresentationController _dialogueBoxPresentation;
    private ScenePresentation _scenePresentation;
    private InlineCommandTrack _inlineCommands;

    // 줄을 보이는 자리 — 에피소드 재생기가 줄을 넘긴다. 정지가 지금 줄을 끊는 자리(ILineAborter)이기도 하다.
    private LinePresentationHost _lineHost;

    // 넘김의 계약 — 에피소드 재생기(SampleBootstrap.Script.cs의 CreateEpisodeNodeRunner).
    private ILineAdvance _lineAdvance;

    // 화면(_kedUI)이 먼저 서 있어야 한다 — 대사창 · 선택지 상자 · 재생 화면 전환을 화면 쪽에서 받는다.
    private PresentationRuntime AssemblePresentation()
    {
        // 재생의 시계를 읽는 것들 — 줄의 머무름 · 글자 사이의 기다림. 줄의 간격(InlineCommandTrack)과 이모지(Update)도 같은 시계다.
        _lineDisplayState = new LineDisplayState(_playbackClock);
        ellipsisBreathTypewriter.UseClock(_playbackClock);

        BootstrapPresentationRoots();

        BootstrapAudioSystem();

        BootstrapPresentationSession();

        BootstrapLinePresentation();

        CreateScenePresentation();

        BootstrapPlaybackControls();

        BootstrapEquivalenceHarness();

        BootstrapPlaybackTools();

        return new PresentationRuntime(
            _scenePresentation,
            _playbackFeatureController,
            _dialogueAdvanceDispatcher,
            _linePresentationFlow,
            _rollbackHistory,
            _backlogRecorder,
            vnAdvanceInputPoller);
    }

    private void BootstrapPresentationRoots()
    {
        // 무대는 스키마가 세운다(StageRigSchema). 씬에는 뷰포트 층만 있다.
        // 본 무대만 미리 세우고, 덮는 화면은 같은 mount 아래에 대본이 부를 때 선다.
        StageRigBuilder stageRigBuilder = new();
        _stageRigs = new StageRigRegistry(stageRigBuilder) { OverlayMount = stage.StageMount };
        _stageRigs.Build(stage.StageMount, MainStageKey);

        // 무대 틀(창)은 리그 다음에 - 창이 무대 루트를 감싼다. 덮는 화면의 틀은 그 화면이 설 때 선다.

        _stageFrames = new StageFrameRegistry(_stageRigs);

        // 촬영소 — 대사창 초상의 인물이 서는 화면 밖 무대(키 studio). 화면의 무대 목록에 들지 않는다.
        if (portraitFramePreset == null)
        {
            Debug.LogWarning(
                "[연출 조립] 초상 프리셋(PortraitFramePresetDBSO)이 연결되지 않았다. 코드 기본값으로 연다 — " +
                "Create › Ked › Presentation › Portrait Frame Preset으로 에셋을 만들어 조립에 연결하면 재생 중에 고친 값이 남는다.");

            portraitFramePreset = ScriptableObject.CreateInstance<PortraitFramePresetDBSO>();
        }

        _portraitStudio = PortraitStudio.Build(
            _stageRigs,
            _presentationStage,
            characterFocusTuningDb,
            stage.StageMount.GetComponentInParent<Canvas>(),
            portraitFramePreset);

        // 깊이가 샷에 반응하는 곡선 — level 눈금(배경 쪽 끝은 지금 far 값 · 인물 범위는 평평)에 세기를 곱한다.
        _presentationResponseRig = new PresentationShotResponseSystem(
            _stageRigs,
            _presentationStage.characterRigs,
            LayerProfileCurve.DefaultByLevel.WithStrength(depthResponseStrength));
        _screenEffectRig = EnsureScreenEffectRig();

        if (screenFocusGridOverlay != null)
            screenFocusGridOverlay.Initialize(_stageRigs);
    }


    private ScreenEffectRig EnsureScreenEffectRig()
    {
        ScreenEffectRig screenEffectRig = stage.ScreenEffectMount.GetComponentInChildren<ScreenEffectRig>(true);

        if (screenEffectRig == null)
        {
            ScreenEffectRigBuilder screenEffectRigBuilder = new();

            RectTransform rigRoot = screenEffectRigBuilder.BuildRigRoot();

            rigRoot.SetParent(stage.ScreenEffectMount, false);

            if (!rigRoot.TryGetComponent(out screenEffectRig))
                screenEffectRig = rigRoot.gameObject.AddComponent<ScreenEffectRig>();
        }

        screenEffectRig.Initialize();

        return screenEffectRig;
    }

    private void BootstrapAudioSystem()
    {
        audioSystem.Initialize(_playbackClock);
    }

    private void BootstrapPresentationSession()
    {
        // Character Rig
        CharRigSlotResolver charRigSlotResolver = new(_stageRigs);
        CharacterRigBuilder characterRigBuilder = new();
        PortraitResolver portraitResolver = new();   // 초상은 프로젝트의 assets/portraits에서(ProjectPictures)

        // 인물의 설정(배율 · 자리 · 이모지의 자리) — 프로젝트의 character.json으로 표 둘을 채운다(SampleBootstrap.Project.cs).
        CreateCharacterTables();

        // 어둡게(dim · stage_dim) — 커맨드는 의도만 넘기고, 이 시스템이 리그마다 밝기를 쓴다.
        _rigDim = new RigDimSystem(_stageRigs, _presentationStage.characterRigs);

        CharacterRigCommandFactory charRigFactory = new(
            _presentationStage,
            charRigSlotResolver,
            characterRigBuilder,
            portraitResolver,
            _roleTuning,
            characterVisualFocusPresetDb,
            characterDepthTuning,
            _presentationResponseRig,
            _rigDim);
        _charRigFactory = charRigFactory;

        // Emoji — 슬롯에 딸려 서는 작은 연출. 캐릭터를 모른다: 설 자리(CharacterPortrait_DepthScale)만 받는다.
        TryLoadEmojis(out _emojis);

        EmojiRigBuilder emojiRigBuilder = new();
        EmojiLocatorSystem emojiLocators = new(_presentationStage, _emojiLocatorTuning, emojiDefaultRootSpace);
        _emojiPlayback = new EmojiPlaybackSystem(emojiRigBuilder, emojiLocators);

        EmojiRigCommandFactory emojiFactory = new(
            _presentationStage,
            emojiRigBuilder,
            _emojis,
            _emojiPlayback,
            emojiLocators);
        _emojiFactory = emojiFactory;

        ShotResponseCommandFactory presentationShotFactory = new(_presentationResponseRig);

        // Presentation Control
        PresentationControlCommandFactory presentationControlFactory = new(_presentationStage);

        // Audio
        AudioCommandFactory audioFactory = new(audioSystem);

        // 무대 리그 — 마스크(stage_mask)(stage-rig.md)
        StageRigCommandFactory stageRigFactory = new(
            stageMaskMotionPresetDb,
            _stageRigs);

        // 무대 틀 — 컷인 창(stage-frame.md)
        StageFrameCommandFactory stageFrameFactory = new(
            _stageFrames,
            cutInPreset);

        ScreenEffectCommandFactory screenEffectFactory = new(
            _screenEffectRig,
            screenFlashPresetDb,
            screenNoisePresetDb,
            screenVignettePresetDb,
            screenCoverPresetDb);

        CompositeCommandFactory factory = new(
            charRigFactory,
            emojiFactory,
            presentationShotFactory,
            presentationControlFactory,
            audioFactory,
            stageRigFactory,
            stageFrameFactory,
            screenEffectFactory);

        commandExecutor.Initialize(factory);

        PlaybackCompressionPolicy pacePolicy = new(_playbackState, _seekState);

        _presentationScopeSession = new(
            commandExecutor,
            pacePolicy);
    }

    private void BootstrapLinePresentation()
    {
        CommandPlaybackDriver playbackDriver = new(commandExecutor, _presentationScopeSession);

        // 대사창 · 선택지 상자는 화면 쪽(새 예제 UI)이 넘긴다.
        IPresentationDialogueBoxView dialogueSurfaceBox = _kedUI.DialogueBox
            ?? throw new InvalidOperationException("[연출 조립] 대사창(DialogueBox)이 없다.");

        DialogueBoxCurrentState dialogueBoxState = new();

        // 표면 — 줄의 글이 서는 곳(docs/PLAN_line-surfaces.md). 기본은 대사창이다.
        LineSurfaceTable lineSurfaces = new(
            new DialogueBoxSurface(dialogueSurfaceBox, _dialogueSurfaceState, _kedUI.SurfaceLayoutDb, _portraitStudio));

        // 쌓이는 글(#stack) · 메신저(#msg) — 화면이 있을 때만 올린다. 없으면 그 줄은 대사창에 선다.
        if (_kedUI.Stack != null)
            lineSurfaces.Register(DialogueBoxKind.Stack, new StackSurface(_kedUI.Stack));

        if (_kedUI.Messenger != null)
            lineSurfaces.Register(DialogueBoxKind.Messenger, new MessengerSurface(_kedUI.Messenger));

        DialogueBoxPresentationController dialogueBoxPresentationController = new(
            dialogueBoxState,
            lineSurfaces,
            _dialogueSurfaceState,
            speakerPolicyDb);
        _dialogueBoxPresentation = dialogueBoxPresentationController;

        TryLoadMotions(out _motions);

        // 배경(bg_*)도 캐릭터 리그로 선다 — 캐스팅하지 않은 슬롯. 리그 프리팹은 하나다.
        // 그림 팝업은 브리지가 그림 리그로 푼다 — 프리셋(배율 · 페이드 길이)은 브리지가 읽는다.
        if (popupPreset == null)
        {
            Debug.LogWarning(
                "[연출 조립] 그림 팝업 프리셋(PopupPresetDBSO)이 연결되지 않았다. 코드 기본값(배율 0.91 · 0.45초 · 0.3초)으로 연다 — " +
                "Create › Ked › Presentation › Popup Preset으로 에셋을 만들어 조립에 연결하면 런타임에서 편집할 수 있다.");
        }

        StageCommandBridge commandBridge = new(
            rigPrefab,
            _motions,
            popupPreset);
        _commandBridge = commandBridge;

        commandBridge.Bind(
            _presentationStage,
            dialogueBoxPresentationController);

        LineBoundary lineBoundary = new(
            _backlogRecorder,
            _rollbackHistory);

        LineHurrySpeedController lineHurrySpeed = new(ellipsisBreathTypewriter);
        _lineVoice = new LineVoiceController(audioSystem.Voice);
        _sceneBgm = new SceneBgmController(audioSystem.Bgm);

        StepHead stepHead = new(
            playbackDriver,
            _playbackState,
            _lineVoice,
            _sceneBgm);

        // 대사 줄의 앵커(<<at>> · [beat]) — 줄에 들어갈 때 앵커를 짓고, 앞 앵커는 줄이, 글 표지는 타자기가 글자 자리에서 연다.
        InlineCommandTrack inlineCommands = new(
            commandBridge,
            playbackDriver,
            _presentationScopeSession,
            _playbackState,
            _playbackClock);
        _inlineCommands = inlineCommands;

        // 글 없는 구간 — 줄의 앞 앵커와 노드 끝의 암묵 스텝. 줄이 앞 앵커를 제 것으로 실행한다.
        StageStepFlow stageStepFlow = new(
            stepHead,
            inlineCommands,
            _lineDisplayState,
            dialogueBoxPresentationController,
            _playbackState,
            _presentationScopeSession);

        _linePresentationFlow = new LinePresentationFlow(
            lineBoundary,
            _lineDisplayState,
            _seekState,
            dialogueBoxPresentationController,
            ellipsisBreathTypewriter,
            stepHead,
            stageStepFlow,
            inlineCommands,
            lineHurrySpeed);

        _linePresentationFlow.CapturePreviewState =
            new PreviewStageCapture(_presentationStage, _presentationResponseRig, _rigDim, _screenEffectRig).Capture;

        _lineHost = new LinePresentationHost(_linePresentationFlow, _playbackState);

        // 타자기가 글을 보이는 동안 부르는 쪽 — 자동 진행, 글자 자리의 앵커.
        ellipsisBreathTypewriter.RevealHandlers = new List<ILineRevealHandler>
        {
            autoAdvanceScheduler,
            inlineCommands,
        };


        //    선택지 상자(_kedUI.OptionsBox)와 항목 프리팹은 진행 층의 ChapterOptionsView가 쓴다(InstallProgression).
    }

    private void CreateScenePresentation()
    {
        // 줄을 내는 것 — 에피소드 재생기(구운 대본).
        IEpisodeNodeRunner nodeRunner = CreateEpisodeNodeRunner();

        _scenePresentation = new ScenePresentation(
            nodeRunner,
            _kedUI.Flow,
            _rollbackHistory,
            _lineHost,
            _presentationResponseRig,
            _screenEffectRig,
            _stageRigs,
            _rigDim,
            _stageFrames,
            audioSystem,
            _sceneBgm,
            _presentationStage,
            _dialogueSurfaceState,
            _dialogueBoxPresentation,
            _presentationScopeSession,
            _episodeSkipController,
            _seekState);
    }

    // 입력 폴러의 연결은 여기서 하지 않는다 — 재생 호스트가 정해진 뒤 PresentationRuntime.AttachHost가 한다.
    private void BootstrapPlaybackControls()
    {
        autoAdvanceScheduler.Initialize(
            _playbackState,
            _dialogueAdvanceDispatcher,
            _lineVoice,
            () => Time.unscaledTimeAsDouble);

        RapidSkipController rapidSkipController = new(
            _dialogueAdvanceDispatcher);

        _episodeSkipController.Initialize(
            _dialogueAdvanceDispatcher);

        // 시작은 언제나 보통 배율이다.
        _playbackClock.SetRate(PlaybackClock.NormalRate);

        _playbackFeatureController = new PlaybackFeatureController(
            _playbackState,
            _playbackClock,
            _lineDisplayState,
            _seekState,
            ellipsisBreathTypewriter,
            _backlogRecorder,
            autoAdvanceScheduler,
            rapidSkipController,
            _episodeSkipController,
            _rollbackHistory,
            _lineVoice);

        AdvanceGate advanceGate = new(
            _playbackState,
            _seekState,
            _presentationScopeSession);

        _dialogueAdvanceDispatcher.Initialize(
            advanceGate,
            _lineAdvance,
            _lineDisplayState,
            _playbackState);
    }

    private void BootstrapEquivalenceHarness()
    {
        if (!enableEquivalenceHarness)
            return;

        GameObject harnessGo = new("StageEquivalenceHarness");
        harnessGo.transform.SetParent(transform, false);

        StageEquivalenceHarness harness = harnessGo.AddComponent<StageEquivalenceHarness>();
        _equivalenceHarness = harness;

        harness.Initialize(
            _rollbackHistory,
            _episodeScriptRunner,
            _presentationScopeSession,
            _presentationStage,
            _presentationResponseRig,
            _stageRigs,
            _dialogueAdvanceDispatcher,
            _motions,
            _emojis,
            ReadsProjectFolder ? _gameFolder : DialogueFolder);
    }

    // 개발 도구(IPlaybackToolHook) — 녹화기 등. 하네스처럼 조립 루트가 안쪽 부품을 넘긴다.
    // 재생을 막지 않는 것은 도구의 규약이다(구현이 지킨다) — 여기서는 감싸지 않는다.
    private void BootstrapPlaybackTools()
    {
        if (playbackTools == null || playbackTools.Length == 0)
            return;

        PlaybackToolServices services = new(
            _episodeScriptRunner,
            _episodeScriptRunner,
            _dialogueAdvanceDispatcher,
            _linePresentationFlow,
            _rollbackHistory);

        foreach (MonoBehaviour tool in playbackTools)
        {
            if (tool is IPlaybackToolHook hook)
                hook.OnPlaybackAssembled(services);
            else
                Debug.LogError(
                    $"[재생 도구] '{(tool != null ? tool.name : "빈 칸")}'은 IPlaybackToolHook이 아니다 — 부르지 않았다.", this);
        }
    }

    // ── 작가 자산 — TextAsset이 정본이다(빌드에서도 읽힌다). 안 꽂혀 있으면 에디터에서만 옛 경로의 파일을 읽는다 ──
    // 프로젝트 폴더를 읽는 길이면 꽂힌 것을 보지 않고 디스크의 game/에서 읽는다(SampleBootstrap.Project.cs).

    // 읽기 함수 둘은 "다 읽었는가"를 돌려준다. 못 읽은 파일(깨진 JSON · 빈 문서)은 오류를 남기고 0개로 둔다.
    //   시작할 때 — 돌려준 값을 보지 않는다. 읽힌 만큼으로 돈다.
    //   재생 중 다시 읽을 때 — false면 옛 목록을 지킨다(아래 "작가 자산 다시 읽기").

    private bool TryLoadMotions(out MotionLibrary motions)
    {
        if (ReadsProjectFolder)
            return TryReadProjectMotions(out motions);

        bool allRead = TryLoadFirstMotions(out motions);

        // 더 읽을 파일 — 꽂은 차례대로 더한다. 겹친 이름은 MotionLibrary.With가 소리 낸다.
        if (moreMotionsJson != null)
        {
            foreach (TextAsset more in moreMotionsJson)
            {
                if (more == null)
                    continue;

                if (!TryParseMotions(more.text, more.name, out MotionLibrary parsed))
                    allRead = false;

                motions = motions.With(parsed, more.name);
            }
        }

        return allRead;
    }

    private bool TryLoadFirstMotions(out MotionLibrary motions)
    {
        if (motionsJson != null)
            return TryParseMotions(motionsJson.text, motionsJson.name, out motions);

        string json = ReadBundleFileEditorOnly(MotionLibrary.BundleFileName);

        if (json == null)
        {
            motions = MotionLibrary.Empty;
            return true;
        }

        return TryParseMotions(json, MotionLibrary.BundleFileName, out motions);
    }

    private static bool TryParseMotions(string json, string sourceLabel, out MotionLibrary motions)
    {
        // 무대가 모션을 트는 리그 둘의 스키마로 검증한다 — 캐릭터(motion)와 카메라(shot_shake).
        if (MotionLibrary.TryParse(json, sourceLabel, MotionLibrary.StageRigNodeIds, out motions, out string why))
            return true;

        Debug.LogError($"[작가 자산] {sourceLabel}: {why}. 이 파일의 모션은 읽지 못했다.");
        motions = MotionLibrary.Empty;
        return false;
    }

    private bool TryLoadEmojis(out EmojiLibrary emojis)
    {
        if (ReadsProjectFolder)
            return TryReadProjectEmojis(out emojis);

        if (emojisJson != null)
            return TryParseEmojis(emojisJson.text, emojisJson.name, out emojis);

        string json = ReadBundleFileEditorOnly(EmojiLibrary.BundleFileName);

        if (json == null)
        {
            emojis = EmojiLibrary.Empty;
            return true;
        }

        return TryParseEmojis(json, EmojiLibrary.BundleFileName, out emojis);
    }

    private static bool TryParseEmojis(string json, string sourceLabel, out EmojiLibrary emojis)
    {
        if (EmojiLibrary.TryParse(json, sourceLabel, out emojis, out string why))
            return true;

        Debug.LogError($"[작가 자산] {sourceLabel}: {why}. 이 파일의 이모지는 읽지 못했다.");
        emojis = EmojiLibrary.Empty;
        return false;
    }

    /// <summary>
    /// 인스펙터에 TextAsset이 없을 때의 길. 에디터에서는 대본 폴더의 파일을 읽어 주되 소리 낸다 —
    /// 같은 코드가 빌드에서는 파일을 못 보므로(Application.dataPath는 빌드에 없다) 거기서는 0개다.
    /// 파일이 없으면 조용히 null — 자산을 안 쓰는 프로젝트가 정상 경로다.
    /// </summary>
    private static string ReadBundleFileEditorOnly(string fileName)
    {
#if UNITY_EDITOR
        string path = System.IO.Path.Combine(DialogueFolder, fileName);

        if (!System.IO.File.Exists(path))
            return null;

        Debug.LogWarning(
            $"[연출 조립] {fileName}을 파일 경로로 읽었다 — 빌드에서는 읽히지 않는다. " +
            "SampleBootstrap의 '작가 자산'에 TextAsset을 꽂을 것.");

        return System.IO.File.ReadAllText(path);
#else
        return null;
#endif
    }

    // ── 작가 자산 다시 읽기 (docs/PLAN_author-asset-reload.md · docs/PLAN_player.md §5.2) ─────────────
    // 저작 툴이 저장한 모션 · 이모지 · 대본을 재생을 멈추지 않고 본다.
    //
    //   Update → WatchAuthorAssets: 0.5초마다 파일의 고친 시각을 본다
    //     → 바뀐 것만 시작할 때와 같은 함수로 다시 읽는다(대본은 그 파일만 다시 굽는다)
    //     → 다 읽었으면 목록을 받아 쥔 곳에 넘긴다. 못 읽은 파일이 있으면 옛 목록을 지킨다
    //     → 넘겼으면 지금 줄을 다시 재생한다(ReplayCurrentLine — 인스펙터의 칸으로 끈다)
    //   프로젝트 폴더를 읽는 길은 같은 박자로 새 파일 · 없어진 파일 · 진행 JSON · 툴의 요청 파일도 본다(WatchProjectFolder).
    //
    // 어느 파일을 살피는지는 읽는 길에 달렸다:
    //   프로젝트 폴더를 읽는 길 — game/의 파일을 디스크에서 바로 다시 읽는다. 에디터의 재생과 빌드한 플레이어 모두
    //                             (WatchProjectFolder — SampleBootstrap.Project.cs).
    //   지금의 길(유니티 에셋)   — 인스펙터에 꽂힌 파일 · 대본 폴더의 대본. 유니티에 다시 들이게 해야 하므로 에디터에서만
    //                             (ReloadChangedAssets). 빌드된 게임은 시작할 때 한 번 읽는다.
    //
    // 새 목록은 그 뒤에 오는 motion · shot_shake · emoji부터 쓰인다 — 이미 도는 것은 제 것으로 끝까지 돈다.
    // 그래서 지금 줄을 다시 재생해 고친 것을 보인다. 칸을 껐으면 T(지금 줄) · R(앞 줄)로 직접 다시 본다.
    // 목록을 받아 쥐는 곳을 더하면 ReloadMotions · ReloadEmojis에도 더한다.
    //
    // 저작 툴을 만지는 동안 이 창은 뒤에 있다. 그때에도 재생과 살피기가 도는 것은 프로젝트 설정(Run In Background)이 켜져 있어서다.

    private const float AuthorAssetWatchInterval = 0.5f;

    private float _nextAuthorAssetWatchTime;

    private void WatchAuthorAssets()
    {
        // 조립이 서지 않았으면(진행 데이터가 없어 Awake가 일찍 끝남) 넘길 곳이 없다.
        if (_commandBridge == null)
            return;

        if (Time.unscaledTime < _nextAuthorAssetWatchTime)
            return;

        _nextAuthorAssetWatchTime = Time.unscaledTime + AuthorAssetWatchInterval;

        // 프로젝트 폴더를 읽는 길 — 다시 훑기 · 진행 다시 싣기 · 툴의 요청까지 한 박자로 한다(SampleBootstrap.Project.cs).
        if (ReadsProjectFolder)
        {
            WatchProjectFolder();
            return;
        }

        // 지금의 길(유니티 에셋) — 여럿이 바뀌었으면 모두 넘긴 뒤에 한 번만 다시 재생한다.
        if (ReloadChangedAssets())
        {
            _linePresentationFlow.InvalidateTimePreview();
            if (replayLineWhenAuthorAssetsChange)
                ReplayCurrentLine();
        }
    }

    // 지금 줄을 처음부터 다시 재생한다 — T 키와 같은 길이다(AdvanceInputPoller): 표적을 지금 줄로 정하고, 호스트가 장면을 다시 돈다.
    // 재생 중이 아니거나(타이틀 · 메뉴) 이미 되감는 중이면 아무 일도 하지 않는다.
    private async void ReplayCurrentLine()
    {
        try
        {
            IPlaybackHost host = _runtime.Host;

            if (host == null || !host.IsRunning)
                return;

            if (_progressionLauncher.PreviewTimeUs is long atUs)
            {
                if (_rollbackHistory.GetCurrentPoint(out RollbackPoint point))
                    GoToLine(point.lineId, "작가 자산을 다시 읽음", previewLine: true, atUs: atUs);
                return;
            }

            if (!_runtime.Features.RequestReplayCurrentLine())
                return;

            await host.RequestReplayAsync();
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }
    }

    // 다시 읽어 넘겼으면 true.
    private bool ReloadMotions()
    {
        if (!TryLoadMotions(out MotionLibrary motions))
        {
            // 툴이 쓰는 도중의 파일일 수 있다 — 파일이 다시 바뀌면 다시 읽는다.
            Debug.LogError("[작가 자산] 모션 파일을 다 읽지 못했다 — 옛 목록을 그대로 쓴다.", this);
            return false;
        }

        _motions = motions;
        _commandBridge.UseMotions(_motions);

        if (_equivalenceHarness != null)
            _equivalenceHarness.UseAuthorAssets(_motions, _emojis);

        Debug.Log($"[작가 자산] 모션을 다시 읽었다 — {_motions.Count}개. 이 뒤에 오는 motion · shot_shake부터 새 것이다.", this);
        return true;
    }

    // 다시 읽어 넘겼으면 true.
    private bool ReloadEmojis()
    {
        if (!TryLoadEmojis(out EmojiLibrary emojis))
        {
            Debug.LogError("[작가 자산] 이모지 파일을 다 읽지 못했다 — 옛 목록을 그대로 쓴다.", this);
            return false;
        }

        _emojis = emojis;
        _emojiFactory.UseLibrary(_emojis);

        if (_equivalenceHarness != null)
            _equivalenceHarness.UseAuthorAssets(_motions, _emojis);

        Debug.Log($"[작가 자산] 이모지를 다시 읽었다 — {_emojis.Count}개. 이 뒤에 오는 emoji부터 새 것이다.", this);
        return true;
    }

    // 지금의 길(유니티 에셋)에서 바뀐 것을 다시 읽는다 — 에디터에서만. 하나라도 넘겼으면 true.
    // 빌드에는 다시 들일 에셋 데이터베이스가 없다 — 언제나 false다.
    private bool ReloadChangedAssets()
    {
#if UNITY_EDITOR
        // 파일마다 다 본다 — 하나가 바뀌었다고 나머지의 시각을 건너뛰지 않는다.
        bool motionsChanged = HasChangedOnDisk(motionsJson);

        if (moreMotionsJson != null)
        {
            foreach (TextAsset more in moreMotionsJson)
            {
                if (HasChangedOnDisk(more))
                    motionsChanged = true;
            }
        }

        bool emojisChanged = HasChangedOnDisk(emojisJson);

        bool reloaded = false;

        if (motionsChanged && ReloadMotions())
            reloaded = true;

        if (emojisChanged && ReloadEmojis())
            reloaded = true;

        // 대본(.yarn) — 바뀐 파일만 다시 굽는다(SampleBootstrap.Script.cs "대본 다시 굽기").
        if (ReloadChangedDialogueScripts())
            reloaded = true;

        return reloaded;
#else
        return false;
#endif
    }

#if UNITY_EDITOR
    // 경로 → 마지막으로 본 고친 시각.
    private readonly Dictionary<string, DateTime> _authorAssetWriteTimes = new(StringComparer.Ordinal);

    // 꽂힌 파일이 지난번에 본 뒤로 디스크에서 바뀌었는가. 바뀌었으면 유니티에 다시 들이게 한다 — TextAsset의 글이 새 내용이 된다.
    // 처음 보는 파일은 시각만 적어 둔다(시작할 때 읽은 것이 그 내용이다).
    private bool HasChangedOnDisk(TextAsset asset)
    {
        if (asset == null)
            return false;

        return HasChangedOnDisk(UnityEditor.AssetDatabase.GetAssetPath(asset));
    }

    // 프로젝트 안의 자리로 — 대본 에셋처럼 TextAsset이 아닌 것도 같은 길로 본다.
    private bool HasChangedOnDisk(string path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
            return false;

        DateTime writeTime = System.IO.File.GetLastWriteTimeUtc(path);

        if (!_authorAssetWriteTimes.TryGetValue(path, out DateTime seen))
        {
            _authorAssetWriteTimes[path] = writeTime;
            return false;
        }

        if (writeTime == seen)
            return false;

        _authorAssetWriteTimes[path] = writeTime;
        UnityEditor.AssetDatabase.ImportAsset(path);
        return true;
    }
#endif
}
