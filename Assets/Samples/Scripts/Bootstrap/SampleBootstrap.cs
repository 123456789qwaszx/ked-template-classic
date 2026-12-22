using System;
using System.Collections.Generic;
using System.IO;
using Ked.Progression;
using Ked.Progression.Save;
using UnityEngine;
using UnityEngine.Serialization;
using KedUI = Ked.Samples.UI;

/// <summary>
/// 예제 씬의 진입점. 연출 런타임을 세우고, 진행 호스트(ProgressionLauncher)를 붙인다.
/// 재생은 언제나 챕터 → 장면 → 에피소드다. 재생할 것은 스토리 폴더가 정한다 —
/// 폴더(하위 폴더 포함)에 든 챕터 JSON(*.progression.json)을 모두 챕터 카드로 세우고, 타이틀의 [처음부터]가 그 카드 화면을 연다
/// (docs/PLAN_story-example.md). ked-story-director가 낸 exported/를 그 폴더에 두면 된다.
/// 프로젝트 폴더(씬의 칸이나 명령줄의 --project)를 받으면 유니티 에셋 대신 그 폴더의 game/을 디스크에서 읽는다 —
/// 에디터의 재생과 빌드한 플레이어가 같은 길이다(SampleBootstrap.Project.cs · docs/PLAN_player.md).
/// 장면 경계 저장 → 슬롯·갈라지기를 쓰고, 연출 기억 문자열을 진행 저장의 HostState 칸에 둔다.
///
/// 연출 런타임의 조립은 부분 파일 SampleBootstrap.Presentation.cs(AssemblePresentation)가 직렬화 필드를 바로 읽어 한다.
/// 그 위에 진행 호스트와 저장을 얹는다.
///
/// 화면은 새 예제 UI(화면 묶음 Samples/UI/Kit + 흐름·바인딩 Samples/UI/App, UIPresentationFlow 위)다.
/// Resources/KedUI/KedUICanvas를 띄우고(KedUIHost.Prepare) 흐름(KedUIHost.Flow)에 호스트를 직접 넘긴다.
/// 캔버스가 없으면(빌더 Tools/Ked UI/Build Sample UI 실행 전) 아무것도 세우지 않고 알린다.
/// 연출 무대(배경·인물·화면 효과)는 씬의 무대 캔버스에 놓인 PresentationUIRoot가 그리고, 새 UI는 그 위 캔버스에 얹힌다.
///
/// 회차의 끝은 챕터의 끝이다 — Classic은 마지막 장면 확정 알림에 끝 카드를 연결한다.
/// UI의 흐름·바인딩(Samples/UI/App)은 이 기본 어셈블리에 있어 호스트(ProgressionLauncher · ManualSaveFlow · 무대)를 직접 받는다.
///
/// 스크립트 GUID는 예전 VNAppBootstrap 그대로다 — 씬에 직렬화된 값이 유지된다.
///
/// 리그 프리팹은 IRigPrefabSource로도 내준다 — 본체의 튜닝 덤프 도구가 이 계약으로 찾는다.
/// </summary>
public partial class SampleBootstrap : MonoBehaviour, IRigPrefabSource, IDepthRigSource
{
    RectTransform IRigPrefabSource.CharacterRigPrefab => rigPrefab;

    // 편집기의 깊이 리그 도구(Ked/깊이 리그)가 재생 중인 무대를 찾는 길 — 조립 전에는 무대 · 시스템이 null이다.
    PresentationStage IDepthRigSource.DepthRigStage => _presentation?.Stage;
    SlotDepthSystem IDepthRigSource.DepthRigSystem => _presentation?.SlotDepth;
    CharacterDepthTuningSO IDepthRigSource.DepthRigTuning => characterDepthTuning;

    private PresentationRuntime _runtime;

    // 새 예제 UI(화면 전부).
    private KedUI.KedUIHost _kedUI;

    // 진행·저장
    private ProgressionDriver _progressionDriver;
    private ProgressionLauncher _progressionLauncher;
    private ActiveResumeSaveFlow _activeResumeSaveFlow;
    private ManualSaveFlow _manualSaveFlow;

    private SaveCoordinator _saveCoordinator;
    private SaveSlotService _saveSlotService;
    private PlaythroughForkService _playthroughForkService;
    private LocalSaveMaintenance _saveMaintenance;
    private ILocalSaveStore _localSaveStore;
    private string _saveRoot;
    private IDisposable _saveWriter;
    private KedUI.ClassicLibrary _library;

    private ScenarioDefinition _scenarioDef;

    // 알림 — 오류를 화면과 기록 파일로도 낸다. Awake의 첫 일로 붙인다.
    private PlayerNotices _notices;

    [Header("프로젝트 폴더 — 유니티 바깥의 폴더를 읽는다")]
    [Tooltip("에디터의 재생이 읽을 프로젝트 폴더. 적으면 그 안의 game/을 디스크에서 읽는다 — 진행 JSON(*.progression.json) · 대본(.yarn) · 모션(motions.json · *.motions.json) · 이모지(emojis.json). " +
             "아래의 스토리 폴더 · 작가 자산 칸은 쓰지 않는다. 빌드한 플레이어와 같은 길로 읽는다.\n" +
             "상대 경로는 유니티 프로젝트의 뿌리(Assets의 부모)에서 잰다.\n" +
             "비우면 유니티 에셋을 읽는다(Assets/Dialogue).\n" +
             "빌드한 플레이어는 이 칸을 보지 않는다 — 명령줄의 --project <폴더>, 없으면 실행 파일 곁의 sample-project. docs/PLAN_player.md §5.1")]
    [SerializeField] private string projectFolder = "";

    [Tooltip("오류 · 예외를 화면에도 띄운다(F3으로 닫는다) — 빌드한 플레이어에는 콘솔이 없다. " +
             "끄면 화면에는 띄우지 않는다. 프로젝트 폴더를 읽을 때의 기록 파일(<프로젝트>/player.log)은 이 칸과 상관없이 적는다.")]
    [SerializeField] private bool showProblemsOnScreen = true;

    [Header("스토리 — 폴더의 챕터를 카드로 (에디터의 재생 · Project Folder를 비웠을 때)")]
    [Tooltip("스토리 폴더(프로젝트 경로, 예: Assets/Dialogue/Story). 에디터에서는 재생을 시작할 때마다 이 폴더(하위 폴더 포함)의 " +
             "*.progression.json을 모두 모아 챕터 카드로 세운다 — 파일을 넣고 빼기만 하면 된다. 카드 순서는 ChapterId 순.\n" +
             "대본(.yarn)은 대본 폴더(Assets/Dialogue) 아래에 둔다 — 에디터 재생을 시작할 때 그 폴더를 굽는다.\n" +
             "빌드한 플레이어는 유니티 에셋의 이야기를 읽지 않는다 — 프로젝트 폴더만 읽는다.")]
    [SerializeField] private string storyFolder = "Assets/Dialogue/Story";

    [Header("무대")]
    [Tooltip("연출 무대(배경·인물·화면 효과). 씬의 무대 캔버스에 놓인 PresentationUIRoot. " +
             "화면(타이틀·대사창·선택지·메뉴)은 새 예제 UI가 그 위 캔버스에 띄운다.")]
    [SerializeField] private PresentationUIRoot stage;

    [Header("Sound")]
    [SerializeField] private AudioSystem audioSystem;

    [Header("DialogueBox")]
    [FormerlySerializedAs("_dialogueSpeakerPresentationPolicyDbSo")]
    [SerializeField] private DialogueSpeakerPresentationPolicyDBSO speakerPolicyDb;

    [Header("Presentation")]
    [SerializeField] private CharacterFocusTuningDBSO characterFocusTuningDb;
    [SerializeField] private CharacterVisualFocusPresetDBSO characterVisualFocusPresetDb;

    [SerializeField] private CharacterDepthTuningSO characterDepthTuning;

    [Tooltip("깊이에 따른 카메라 반응의 세기. 0이면 배경과 인물이 한 장처럼 움직이고(시차 없음), 1이면 곡선 그대로다. 재생을 시작할 때 읽는다.")]
    [Range(0f, 1f)]
    [SerializeField] private float depthResponseStrength = 1f;

    [Header("Command")]
    [SerializeField] private CommandExecutor commandExecutor;

    [Header("대사")]
    [SerializeField] private EllipsisBreathTypewriter ellipsisBreathTypewriter;
    [SerializeField] private AutoAdvanceScheduler autoAdvanceScheduler;

    // 선택지는 진행 층(ChapterOptionsView)뿐이다 — 대사 안 선택지(->)를 받는 프리젠터는 없다.

    [Header("저장")]
    [Tooltip("저장과 현재 대본의 호환성을 판별한다. 복원에 영향을 주는 대본 변경 시 값을 올린다.\n" +
             "2 — Yarn 변수 층 제거(2026-09-17). 1로 저장된 회차는 대사가 $작가변수를 읽던 대본이라 재개할 수 없다.\n" +
             "3 — 예제를 두 툴로 다시 냄(2026-11-04). 줄 신원(#line:)과 에피소드 Id(EP01 → Festival_Classroom)가 바뀌었다.")]
    [SerializeField] private string saveContentVersion = "3";

    [Header("VNAdvanceGate")]
    [SerializeField] private AdvanceInputPoller vnAdvanceInputPoller;

    [Header("RigPrefab")]
    [Tooltip("CharacterRig prefab used for command presentation. 배경(bg_*)도 이 리그로 선다 — 캐스팅하지 않은 슬롯. " +
             "Empty fields bake a complete rig from CharacterRigSchema at runtime. " +
             "Prefab the baked result when you need performance setup, external systems, response targets, or shot helpers.")]
    [SerializeField] private RectTransform rigPrefab;

    [Header("작가 자산")]
    [Tooltip("대본 번들 곁의 motions.json(Ked/Motion/Export motions.json으로 낸 것). 비우면 에디터에서만 Assets/Dialogue/motions.json을 읽는다 — 빌드에서는 읽지 않는다.")]
    [SerializeField] private TextAsset motionsJson;

    [Tooltip("더 읽을 모션 파일 — motionsJson 뒤에 차례로 더한다(몸짓은 모션 툴이 쓰는 파일, 잰 클립은 다른 도구가 쓰는 파일처럼 나눠 둘 때). " +
             "같은 이름이 두 파일에 있으면 오류를 남기고 앞의 것을 쓴다.")]
    [SerializeField] private TextAsset[] moreMotionsJson;

    [Tooltip("대본 번들 곁의 emojis.json — 이모지의 구성(이름 · 오프셋 · 리그들). 비우면 에디터에서만 Assets/Dialogue/emojis.json을 읽는다.")]
    [SerializeField] private TextAsset emojisJson;

    [Tooltip("재생 중에 모션 · 이모지 · 대본 파일이 바뀌어 다시 읽었을 때, 지금 줄을 알아서 다시 재생한다(T 키와 같은 일). " +
             "끄면 다시 읽기만 한다 — 고친 것은 T나 R로 직접 다시 본다.\n" +
             "다시 읽기는 에디터의 재생에서, 그리고 프로젝트 폴더를 읽는 길이면 빌드한 플레이어에서도 돈다.")]
    [SerializeField] private bool replayLineWhenAuthorAssetsChange = true;

    [Tooltip("이모지의 자리를 적지 않은 인물(character.json)의 로케이터 자리 — 인물의 발(슬롯의 아래 가운데)에서 잰 px, y 위. 머리 높이쯤으로 둔다.")]
    [SerializeField] private Vector2 emojiDefaultRootSpace = new(0f, 800f);

    [Header("등가성 하네스")]
    [Tooltip("켜면 재생 중 라인마다 (코어 리듀서로 접은 상태) vs (실제 무대)를 비교하고 " +
             "종료 시 EquivalenceReports/*.json을 남긴다. 판정 전용 — 재생에 영향 없음.")]
    [SerializeField] private bool enableEquivalenceHarness;

    [Header("재생 도구")]
    [Tooltip("조립이 끝나면 부를 개발 도구(IPlaybackToolHook 구현 — 녹화기 등). 재생에 영향을 주지 않는다. 비우면 아무 일도 하지 않는다.")]
    [SerializeField] private MonoBehaviour[] playbackTools;

    [Header("UI")]
    [FormerlySerializedAs("screenNoisePresetDbso")]
    [SerializeField] private ScreenNoisePresetDBSO screenNoisePresetDb;
    [FormerlySerializedAs("screenVignettePresetDbso")]
    [SerializeField] private ScreenVignettePresetDBSO screenVignettePresetDb;
    [FormerlySerializedAs("screenFlashPresetDbso")]
    [SerializeField] private ScreenFlashPresetDBSO screenFlashPresetDb;
    [Tooltip("화면 덮개(screen_cover)의 색 프리셋. 비우면 코드 기본값(black · white)으로 덮고 경고한다.")]
    [SerializeField] private ScreenCoverPresetDBSO screenCoverPresetDb;

    [FormerlySerializedAs("stageMaskMotionPresetDbSo")]
    [SerializeField] private StageMaskMotionPresetDBSO stageMaskMotionPresetDb;

    [Tooltip("컷인 판 모양 · 크기 · 등장/퇴장 모션. 비우면 코드 기본값(원본 게임 실측)으로 열고 경고한다.")]
    [SerializeField] private CutInPresetDBSO cutInPreset;

    [Tooltip("그림 팝업 배율 · 페이드 길이 — 파서가 popup을 그림 리그로 풀 때 읽는다. 뒷막은 대본이 stage_dim으로 깐다. 비우면 코드 기본값으로 열고 경고한다.")]
    [SerializeField] private PopupPresetDBSO popupPreset;

    [Tooltip("대사창 초상(#portrait)의 값 — 카메라가 찍는 곳 · 범위, 초상 칸의 자리 · 크기. 재생 중에 이 에셋을 고치면 바로 보이고 값이 남는다. 비우면 코드 기본값으로 열고 경고한다.")]
    [SerializeField] private PortraitFramePresetDBSO portraitFramePreset;

    [Tooltip("화면 지점 덧그림(F1) — place에 적는 값의 격자(docs/PLAN_move-axes.md §10). 빌드에서는 비어 있다.")]
    [SerializeField] private ScreenFocusGridOverlay screenFocusGridOverlay;

    private void Awake()
    {
        // 알림을 먼저 붙인다 — 이 뒤에 나는 오류는 화면에도 뜬다(콘솔이 없는 빌드에서 조용히 넘어가지 않게).
        _notices = gameObject.AddComponent<PlayerNotices>();
        _notices.ShowOnScreen = showProblemsOnScreen;

        // 직접 실행한 플레이어는 제 자리를 PC에 적는다 — 툴이 읽어 플레이어를 켠다(SampleBootstrap.Project.cs).
#if KED_PREVIEW_CHECK
        // 임시 빌드를 저작 도구의 기본 Player로 등록하지 않는다.
        PreparePreviewCheck();
#endif

        // 어디서 읽을지를 먼저 정한다 — 프로젝트 폴더인가, 유니티 에셋(에디터의 재생만)인가(SampleBootstrap.Project.cs).
        // 폴더를 읽을 수 없으면 아무것도 세우지 않는다 — 다른 것으로 넘어가지 않는다.
        if (!TryResolveProjectFolder())
        {
            StopWithoutAssembly();
            return;
        }

        // 진행 데이터를 먼저 확인한다 — 없으면 아무것도 세우지 않는다.
#if !KED_PREVIEW_CHECK
        if (_launch == null && !File.Exists(Path.Combine(Application.dataPath, "..", "..", "ked-template.json")))
            WritePlayerLocation();
#endif
        if (!TryBootstrapProgressionData())
        {
            StopWithoutAssembly();
            return;
        }

        try { _saveWriter = LocalFileSaveStore.AcquireWriter(_saveRoot); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError("이 작품의 저장 폴더를 열 수 없습니다. 다른 실행 창을 닫고 쓰기 권한을 확인해 주세요.");
            StopWithoutAssembly();
            return;
        }
        audioSystem.PreferenceScope = "Classic." + Hash128.Compute(_saveRoot.ToLowerInvariant()) + ".";
        _kedUI = CreateKedUI();

        if (_kedUI == null)
        {
            StopWithoutAssembly();
            return;
        }

        _runtime = AssemblePresentation();

        _runtime.AttachHost(InstallProgression());
        InstallProgressionSaves();

        ConfigureKedUI();
        if (ReadsProjectFolder)
            _kedUI.Flow.WatchDialogue(Path.GetDirectoryName(_gameFolder), _launch?.Distribution != true);
    }

    // 조립하지 않고 멈춘다. 입력 폴러는 조립이 연결해 주기 전에는 돌 수 없다(넘김 키를 누르면 null을 부른다) — 함께 멈춘다.
    // 알림(PlayerNotices)은 따로 도는 부품이라 멈추지 않는다 — 왜 서지 못했는지가 화면에 남는다.
    private void StopWithoutAssembly()
    {
        if (vnAdvanceInputPoller != null)
            vnAdvanceInputPoller.enabled = false;

        enabled = false;
    }

    private void OnDestroy()
    {
        if (_progressionLauncher != null)
            _progressionLauncher.PreviewTimeChanged -= OnPreviewTimeChanged;
        if (_activeResumeSaveFlow != null && _runtime?.LineFlow != null)
            _runtime.LineFlow.LineDisplayed -= _activeResumeSaveFlow.Update;
        _library?.Flush(true);
        _saveWriter?.Dispose();
        _presentation?.Dispose();

        // 프로젝트 폴더의 잠금을 놓는다 — 이 뒤로 툴은 꺼진 것으로 본다(SampleBootstrap.Project.cs).
        if (_linePresentationFlow != null) _linePresentationFlow.TimePreviewApplied -= AppliedSeek;
        _studio?.Dispose();
        StopLivePreview();
        ReleaseProjectLock();

        // 읽은 그림을 모두 놓는다(SampleBootstrap.Project.cs — ProjectPictures).
        ProjectPictures.Close();
        ProjectSounds.Close();

        // 인물의 설정을 든 표 둘 — 켤 때 지은 그릇이다(SampleBootstrap.Project.cs).
        Destroy(_roleTuning);
        Destroy(_emojiLocatorTuning);
    }

    #region 화면

    // 새 예제 UI의 캔버스. 빌더가 만든 프리팹이 없거나 세우다 실패하면 null — 예제를 세우지 않는다.
    private KedUI.KedUIHost CreateKedUI()
    {
        KedUI.KedUIHost prefab = Resources.Load<KedUI.KedUIHost>(KedUI.KedUIHost.ResourcePath);

        if (prefab == null)
        {
            Debug.LogError(
                "[예제 UI] Resources/KedUI/KedUICanvas가 없다 — 빌더(Tools/Ked UI/Build Sample UI)를 먼저 실행한다.");
            return null;
        }

        KedUI.KedUIHost host = Instantiate(prefab);
        host.name = prefab.name;

        try
        {
            host.Prepare();
            return host;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Debug.LogError("[예제 UI] 새 UI를 세우지 못했다 — 예제를 세우지 않는다.");
            Destroy(host.gameObject);
            return null;
        }
    }

    private void ConfigureKedUI()
    {
        _kedUI.Flow.Configure(
            _runtime,
            _presentation.State,
            vnAdvanceInputPoller,
            ellipsisBreathTypewriter,
            audioSystem,
            _episodeScriptRunner,
            stage,
            _progressionLauncher,
            _manualSaveFlow,
            StoryCard(),
            HasProgressionResumePoint,
            _scenarioDef);
    }

    // 타이틀 오른쪽 카드. 글자는 UI 글자 표의 키. 스토리 폴더의 내용은 무엇이든 될 수 있어 고를 그림이 없다 — 중립 바탕.
    private static KedUI.KedExampleCard StoryCard() => new()
    {
        NameKey = "example.story.name",
        TitleKey = "example.story.title",
        SummaryKey = "example.story.summary",
        Preview = null,
    };

    #endregion

    #region 진행·저장

    private bool TryBootstrapProgressionData()
    {
        if (string.IsNullOrWhiteSpace(saveContentVersion))
        {
            Debug.LogError("[저장] Save Content Version을 지정해야 한다.");
            return false;
        }

        // 스토리 폴더의 챕터들로 시나리오를 세운다. 세울 것이 없으면 아무것도 세우지 않는다.
        _scenarioDef = ProgressionContentLoader.LoadChapters(CollectStoryChapters(), "story", "스토리");

        if (_scenarioDef == null)
        {
            Debug.LogError(ReadsProjectFolder
                ? $"{ProjectTag} '{_gameFolder}'에서 재생할 챕터를 찾지 못했다. 그 폴더(하위 폴더 포함)에 *{ProgressionFileSuffix}이 있어야 한다."
                : $"[스토리] 스토리 폴더 '{storyFolder}'에서 재생할 챕터를 찾지 못했다. " +
                  "폴더에 *.progression.json(ked-story-director의 exported/)을 넣거나 SampleBootstrap의 Story Folder를 고친다.");

            return false;
        }

        // 저장은 읽는 곳마다 따로 둔다 — 프로젝트 폴더의 것과 견본의 것이 섞이지 않는다.
#if KED_PREVIEW_CHECK
        _saveRoot = Path.Combine(_checkFolder, "saves");
#elif KED_CLASSIC_QA
        string capture = Environment.GetEnvironmentVariable("KED_CAPTURE_ROOT");
        if (string.IsNullOrEmpty(capture) || !Path.IsPathRooted(capture)) return false;
        _saveRoot = Path.Combine(capture, "saves");
        if (Directory.Exists(_saveRoot)) return false;
#else
        _saveRoot = ReadsProjectFolder
            ? ProjectSaveRoot()
            : Path.Combine(Application.persistentDataPath, "saves-story");
#endif

        return true;
    }

    // 챕터 JSON. 프로젝트 폴더를 읽는 길이면 디스크의 game/에서 읽는다(SampleBootstrap.Project.cs).
    // 아니면 스토리 폴더다(에디터의 재생만) — 폴더를 매번 훑는다(넣고 빼면 다음 재생에 바로 보인다).
    // 빌드한 플레이어는 여기까지 오지 않는다 — 프로젝트 폴더를 정하지 못하면 서지 않는다(TryResolveProjectFolder).
    private IReadOnlyList<ChapterSource> CollectStoryChapters()
    {
        if (ReadsProjectFolder)
        {
            List<ChapterSource> chapters = ReadProjectChapters();

            // 시작할 때의 내용을 적어 둔다 — 다시 훑기가 "내용이 정말 바뀌었나"를 이것과 견준다.
            _chapterSignature = SignatureOf(chapters);
            return chapters;
        }

#if UNITY_EDITOR
        if (TryFindStoryChaptersInFolder(out List<TextAsset> found))
            return ToChapterSources(found);

        Debug.LogWarning($"[스토리] 스토리 폴더 '{storyFolder}'가 프로젝트에 없다.");
#endif
        return new List<ChapterSource>();
    }

    // 에셋(TextAsset)의 이름과 글을 꺼낸다 — 싣는 쪽(ProgressionContentLoader)은 글만 받는다. 빈 칸은 뺀다.
    private static List<ChapterSource> ToChapterSources(IReadOnlyList<TextAsset> assets)
    {
        List<ChapterSource> sources = new();

        if (assets == null)
            return sources;

        foreach (TextAsset asset in assets)
        {
            if (asset != null)
                sources.Add(new ChapterSource(asset.name, asset.text));
        }

        return sources;
    }

    private const string ProgressionFileSuffix = ".progression.json";

#if UNITY_EDITOR
    private bool TryFindStoryChaptersInFolder(out List<TextAsset> found)
    {
        found = new List<TextAsset>();

        string folder = (storyFolder ?? "").Trim().Replace('\\', '/').TrimEnd('/');

        if (folder.Length == 0 || !UnityEditor.AssetDatabase.IsValidFolder(folder))
            return false;

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:TextAsset", new[] { folder }))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);

            if (!path.EndsWith(ProgressionFileSuffix, StringComparison.OrdinalIgnoreCase))
                continue;

            TextAsset asset = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(path);

            if (asset != null)
                found.Add(asset);
        }

        return true;
    }
#endif

    private IPlaybackHost InstallProgression()
    {
        CreateSaveServices();

        // 진행 런타임은 아래 계약만 안다. 연출 쪽에서 쓰는 것은 재생 단위(Unit)와 연출 기억(Memory) 둘이다.
        // Progression은 IScenePersistence까지만 안다.
        // Bridge가 연출 기억을 문자열로 꺼내 싣고 SaveCoordinator는 저장 정책만 수행한다.
        // 세워 보기(미리 보기 회차)는 저장하지 않는다 — 런처가 선 뒤에 읽는 람다다(스탯 읽기와 같다).
        ProgressionSaveBridge savePersistence = new(
            _saveCoordinator,
            _runtime.Memory,
            () => _progressionLauncher != null && _progressionLauncher.IsPreview);

        SceneRunner sceneRunner = new SceneRunner(
            _runtime.Unit,
            _kedUI.Adapters.Options,
            savePersistence,
            ((IChapterEndView)_kedUI.Flow).Show);

        sceneRunner.WaitForSaveRetry = _kedUI.Flow.WaitForSaveRetry;
        _progressionDriver = new ProgressionDriver(sceneRunner, new UnityProgressionLog());

        _progressionLauncher = new ProgressionLauncher(
            _progressionDriver,
            _scenarioDef,
            savePersistence,
            _episodeScriptRunner);

        // 툴의 시간표는 글자 사이 무작위 편차를 넣지 않는다. 일반 회차의 Inspector 값은 유지한다.
        ellipsisBreathTypewriter.SuppressJitter = () => _progressionLauncher.IsLinePreview;
        _linePresentationFlow.BeginPreviewTrace = BeginPreviewTrace;
        _progressionLauncher.PreviewTimeChanged += OnPreviewTimeChanged;
        _progressionLauncher.PossibleVisits = (chapter, episode, line) =>
            _scenarioDef.TryGetChapter(chapter, out var definition) && definition.TryGetNode(episode, out var node)
                ? LineLocator.CountPossibleVisits(_scripts, node.DialogueEntryId, line) : 0;

        // 에피소드의 조건이 스탯을 읽는 길. 드라이버가 선 뒤에 꽂아야 람다가 null을 잡지 않는다.
        ProgressionStatFunction statFunction = new(() => _progressionDriver.CurrentState);
        _episodeScriptRunner.UseStatReader(statFunction.Read);

        return _progressionLauncher;
    }

    // 모든 실행 모드에서 로컬 저장을 기본으로 사용한다.
    //
    // 네 책임이 같은 저장소를 공유한다.
    // - Coordinator: 지금 회차의 저장 세션과 Scene 경계
    // - SlotService: 수동 슬롯
    // - ForkService: 과거 지점에서 새 회차 만들기
    // - Maintenance: 참조가 끝난 파일 정리
    private void CreateSaveServices()
    {
        // 저장 계층은 엔진을 모른다. 시계와 로그를 여기서 꽂는다.
        UnityProgressionLog log = new();
        Func<double> clock = () => Time.realtimeSinceStartupAsDouble;

        _localSaveStore = new LocalFileSaveStore(_saveRoot);

        _saveCoordinator = new SaveCoordinator(
            _localSaveStore,
            saveContentVersion,
            clock,
            log);

        _saveSlotService = new SaveSlotService(
            _localSaveStore,
            saveContentVersion,
            log);

        _playthroughForkService = new PlaythroughForkService(
            _localSaveStore,
            saveContentVersion,
            log);

        _saveMaintenance = new LocalSaveMaintenance(_localSaveStore, log);
    }

    // 화면과 무관한 진행 저장: 줄마다 이어하기 지점을 쓰는 것과 수동 저장 유즈케이스. 어느 UI든 같다.
    private void InstallProgressionSaves()
    {
        var bridge = _progressionLauncher.Saves;
        var first = _scenarioDef.StartChapter;
        bool bazaar = first.ChapterId == "dune_bazaar_01";
        string title = bazaar ? "모래 시장" : first.DisplayName;
        if (ReadsProjectFolder)
        {
            string info = Path.Combine(Path.GetDirectoryName(_gameFolder), "ked-project.json");
            try
            {
                if (File.Exists(info))
                {
                    var name = (string)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(info))["name"];
                    if (!string.IsNullOrWhiteSpace(name) && name != "견본 작품" && name != "모래 시장 · 시작 작품")
                        title = name;
                }
            }
            catch (Exception error) { Debug.LogWarning("[작품] 제목을 가져오지 못했습니다. " + error.Message); }
        }
        _library = new KedUI.ClassicLibrary(_saveRoot, _scripts, (LocalFileSaveStore)_localSaveStore,
            saveContentVersion, string.IsNullOrWhiteSpace(title) ? first.ChapterId : title, bazaar);
        _kedUI.Flow.Library = _library;
        _kedUI.Flow.SlotService = _saveSlotService;
        _linePresentationFlow.LineEntering += (line, normal) =>
        {
            _library.Enter(line, normal && !_progressionLauncher.IsPreview);
            audioSystem.Voice.SpeakerId = KedUI.ClassicLibrary.Speaker(line);
            if (!_library.WasRead && _kedUI.Flow.OnlyRead && _runtime.Features != null)
                _runtime.Features.EndRapidSkip();
        };
        _runtime.Features.AllowRapidSkip = () => !_kedUI.Flow.OnlyRead || _library.WasRead;
        _runtime.Features.BeforeReplayVoice = id =>
            audioSystem.Voice.SpeakerId = _scripts.TryFindLine(id, out var line) ? KedUI.ClassicLibrary.Speaker(line) : "";
        _runtime.LineFlow.LineDisplayed += () =>
        {
            if (!_progressionLauncher.IsPreview)
                _library.Shown(_runtime.Features.SkippingEpisode || _kedUI.Flow.Skipping);
        };
        _activeResumeSaveFlow = new(bridge, _progressionLauncher);
        _activeResumeSaveFlow.WriteStatusChanged += _kedUI.Flow.AutoSaveStatus;
        _runtime.LineFlow.LineDisplayed += _activeResumeSaveFlow.Update;
        _manualSaveFlow = new(bridge, _saveSlotService, _playthroughForkService, _progressionLauncher);
    }

    // 이어하기 버튼을 막을지: 지금 콘텐츠로 이어할 수 있는 회차 저장이 있는가. 읽기만 한다 —
    // SaveCoordinator.LoadActiveResumePoint는 회차를 잇는 부수 효과가 있어 쓰지 않고, ProgressionLauncher의 판정을 그대로 옮겼다.
    private bool HasProgressionResumePoint()
    {
        PlaythroughSave save = _localSaveStore.LoadActive();

        if (save == null || save.ChapterCompleted)
            return false;

        if (!string.IsNullOrEmpty(save.ContentVersion) &&
            !string.Equals(save.ContentVersion, saveContentVersion, StringComparison.Ordinal))
            return false;

        _progressionLauncher.Saves.ValidateRestore(save);
        return _progressionLauncher.CanResumeScene(save.ChapterId, save.CurrentEpisodeId);
    }

    #endregion

    private void Start()
    {
        // 조립하지 못했으면(화면이 없다) 갈 곳이 없다.
        if (_kedUI == null)
            return;

        // 명령줄의 --line · --story가 있으면 타이틀에 머물지 않고 그리로 간다(SampleBootstrap.Request.cs).
        if (_launch == null) StartLivePreview();
        if (ReadsProjectFolder && _projectLock != null)
            _studio = StudioConnection.Open(Path.GetDirectoryName(_gameFolder), _launch);
        if (_launch != null)
        {
            if (!_launch.AcceptStart(Environment.GetCommandLineArgs()) || (!_launch.Distribution && _studio == null))
            {
                RejectLaunch();
                Debug.Log("KED_START_REJECTED");
                enabled = false;
                if (!Application.isEditor) Application.Quit(2);
                return;
            }
            _linePresentationFlow.TimePreviewApplied += AppliedSeek;
        }
        if (_studio?.Display.IsPackage == true) StartCoroutine(ObserveRenderedDialogue());
        PlayerStartupLog.Watch(_runtime, titleReady: false);
        _kedUI.Flow.GoToTitle();
#if KED_CLASSIC_QA
        StartCoroutine(_kedUI.Flow.CaptureClassic(Environment.GetEnvironmentVariable("KED_CAPTURE_ROOT")));
        return;
#else
        if (Environment.GetEnvironmentVariable("KED_VERIFY_LAUNCH") == "1")
            StartCoroutine(ReportTitleReady());
        if (_launch?.Home != true) FollowStartRequest();
#endif
    }

    private System.Collections.IEnumerator ReportTitleReady()
    {
        while (!_kedUI.Flow.HomeVisible) yield return null;
        yield return new WaitForEndOfFrame();
        if (_kedUI.Flow.HomeVisible) Debug.Log("KED_TITLE_READY");
    }

    // 런처가 앞 회차를 멈춘 뒤, 새 장면을 열기 전에 호출한다.
    private void OnPreviewTimeChanged(long? atUs)
    {
        if (!atUs.HasValue)
            _livePreview?.Release();
        CommandTweens.StopAll();
        _linePresentationFlow.InvalidateTimePreview();
        _linePresentationFlow.PreviewTimeUs = atUs;
        _runtime.Features.SetTimePreview(atUs.HasValue);
        // 정지 화면에서 나갈 때도 장면이 쌓아 둔 곡과 Hold를 비운다.
        audioSystem.Bgm.SilenceForPreview();
        if (atUs.HasValue)
        {
            _presentation.Clock.AdvanceFrame(0f, Time.maximumDeltaTime);
            audioSystem.Voice.Stop();
            audioSystem.Sfx.StopAll();
        }
    }

    private void Update()
    {
        if (!_progressionLauncher.IsPreview && !_progressionLauncher.IsTransitioning)
        {
            _saveMaintenance?.Tick(Time.realtimeSinceStartupAsDouble);
            _library?.Flush();
        }

        _presentation?.Tick(Time.unscaledDeltaTime, Time.maximumDeltaTime);

        // 저작 툴이 저장한 모션 · 이모지 · 대본을 재생 중에 다시 읽는다(SampleBootstrap.Presentation.cs "작가 자산 다시 읽기").
        if (_launch?.Distribution != true) WatchAuthorAssets();
        PumpLivePreview();
    }

    [ContextMenu("Save/Log current snapshot")]
    private void LogSaveSnapshot()
    {
        if (!Application.isPlaying || _localSaveStore == null)
        {
            Debug.Log("[저장] 진행·저장 예제를 실행한 뒤 저장 snapshot을 확인할 수 있다.");
            return;
        }

        PlaythroughSave snapshot = _localSaveStore.LoadActive();

        if (snapshot == null)
        {
            Debug.Log("[저장] 아직 첫 장면에 진입하지 않아 저장된 회차가 없다.");
            return;
        }

        Debug.Log($"[저장] 현재 확정 snapshot (로컬 envelope 제외)\n{SaveJson.SerializePretty(snapshot)}");
    }
}
