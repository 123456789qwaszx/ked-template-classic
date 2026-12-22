using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ─────────────────────────────────────────────────────────────────────────────
// 연출 기준값 덤프.
//
// 코어(Ked.Presentation.Core)가 유니티 없이 무대를 재구성하려면 재료가 필요하다:
// 리그가 어떤 노드 트리인지, 각 노드의 초기 트랜스폼이 무엇인지, 프리셋 값이 얼마인지.
// 이 JSON들의 스키마가 곧 코어 Tuning 타입의 모양이 된다
// (코어 계약 2: 게임별 값은 코드가 아니라 데이터다).
//
// 원칙 셋:
// - 값은 지금 값 그대로. 이번에 튜닝하지 않는다.
// - 리그 스키마는 빌더 로직을 베껴 적지 않는다 — 실제 빌더로 리그를 세우고
//   실물 RectTransform에서 읽는다(사본 금지). 프리팹도 부트스트랩이 쓰는
//   바로 그 프리팹을 씬에서 꺼내 쓴다.
// - 씬에서는 본체 계약으로만 찾는다(IStageMount · IRigPrefabSource).
//   씬과 화면 프리셋은 Classic이 제공하고 연출 프리셋은 패키지에서 읽는다.
// - 내보낼 수 없는 항목은 건너뛰되 경고 목록에 남긴다. 조용히 빠뜨리지 않는다.
//
// 실행: 메뉴 Ked/U12/Export Presentation Tuning Dump
//       또는 batchmode -executeMethod PresentationTuningExporter.ExportAll
// 출력: <프로젝트 루트>/ExportedTuning/
// ─────────────────────────────────────────────────────────────────────────────
public static class PresentationTuningExporter
{
    private const string ScenePath = "Assets/Samples/Scenes/PresentationSample.unity";

    /// <summary>리그를 세울 때 쓰는 임시 부모. 캡처가 끝나면 지운다.</summary>
    private const string ExportStageName = "__U12ExportStage";

    /// <summary>덤프에서 리그 루트 노드의 키. 코어 RigSchemaLoader와의 규약이다.</summary>
    private const string RootNodeId = "__root";

    // The same exporter runs in the source project and in a UPM consumer.
    private static readonly string PresetRoot =
        (UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PresentationStage).Assembly)?.assetPath
         ?? "Assets/Ked.Presentation") + "/Stage/Presets/";

    private static readonly (string group, string path)[] PresetAssets =
    {
        ("visual-focus",    PresetRoot + "CharacterVisualFocusPresetDB.asset"),
        ("mask-motion",     PresetRoot + "StageMaskMotionPresetDB.asset"),
        ("screen-flash",    PresetRoot + "ScreenFlashPresetDB.asset"),
        ("screen-noise",    PresetRoot + "ScreenNoisePresetDB.asset"),
        ("screen-vignette", PresetRoot + "ScreenVignettePresetDB.asset"),
        ("depth",           PresetRoot + "CharacterDepthTuning.asset"),
        ("focus-tuning",    PresetRoot + "CharacterFocusTuningDB.asset"),
        ("surface-layout",  "Assets/Samples/Settings/DialogueSurfaceLayoutPresetDB.asset"),
    };

    // 이번 범위에 없어서 내보내지 않는 것들. 존재는 기록한다 —
    // 조용히 빠뜨린 것과 알고서 뺀 것은 다르다.
    private static readonly string[] KnownButOutOfScope =
    {
        "Assets/Samples/Settings/DialogueSpeakerPresentationPolicyDB.asset (speaker policy — 범위 밖)",
        "Assets/Data/Generated/CharacterEmojiVisualPreset.asset (emoji preset — 범위 밖)",
        "Assets/Data/Generated/CharacterEmojiLibrary.asset (emoji library — 범위 밖)",
    };

    [MenuItem("Ked/U12/Export Presentation Tuning Dump")]
    public static void ExportAll()
    {
        List<string> warnings = new();

        string outDir = Path.Combine(Path.GetDirectoryName(Application.dataPath)!, "ExportedTuning");
        Directory.CreateDirectory(outDir);
        Directory.CreateDirectory(Path.Combine(outDir, "presets"));

        // 씬을 연다 — 프리팹 배선과 CanvasScaler의 원천이 씬이다.
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        BaseResolutionDto baseResolution = ExportBaseResolution(outDir, warnings);
        ExportRigSchemas(outDir, baseResolution, warnings);
        ExportPresets(outDir, warnings);
        ExportLayerProfile(outDir);
        ExportPortraitDimensions(outDir, warnings);
        ExportBackgroundDimensions(outDir, warnings);
        WriteReport(outDir, warnings);

        Debug.Log($"[PresentationTuningExporter] 완료. out={outDir}, 경고 {warnings.Count}건");
    }

    // ── 기준 해상도 ──────────────────────────────────────────────────
    //
    // 무대 루트 공간의 크기이자 1u 환산의 입력이다. CanvasScaler에서 실측한다.
    // 무대는 무대가 서는 자리를 내주는 쪽(IStageMount)이다 — 예제에서는 PresentationUIRoot.

    private static BaseResolutionDto ExportBaseResolution(string outDir, List<string> warnings)
    {
        BaseResolutionDto dto = new();

        IStageMount stage = FindInScene<IStageMount>();
        CanvasScaler scaler = stage is Component stageComponent
            ? stageComponent.GetComponentInParent<CanvasScaler>(true)
            : null;

        if (scaler == null)
        {
            warnings.Add(
                "무대(IStageMount)의 CanvasScaler를 찾지 못했다. 폴백 1920x1080을 썼다 — 확인 필요.");

            dto.canvasName = "(not found — fallback)";
            dto.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize.ToString();
            dto.referenceResolution = new Vector2(1920f, 1080f);
            dto.matchWidthOrHeight = 0.5f;

            return WriteBaseResolution(outDir, dto);
        }

        dto.canvasName = scaler.gameObject.name;
        dto.uiScaleMode = scaler.uiScaleMode.ToString();
        dto.referenceResolution = scaler.referenceResolution;
        dto.matchWidthOrHeight = scaler.matchWidthOrHeight;

        // 좌표 해석의 전제가 흔들리는 조건은 소리를 낸다.
        if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
        {
            warnings.Add(
                $"프레젠테이션 CanvasScaler가 ScaleWithScreenSize가 아니다({scaler.uiScaleMode}). " +
                "기준 해상도 좌표 전제가 흔들린다 — 확인 필요.");
        }

        if (dto.referenceResolution.x <= 0f || dto.referenceResolution.y <= 0f)
        {
            warnings.Add(
                $"referenceResolution이 유효하지 않다({dto.referenceResolution}). " +
                "코어의 1u 환산·루트 공간 크기가 여기서 온다 — 확인 필요.");
        }

        return WriteBaseResolution(outDir, dto);
    }

    private static BaseResolutionDto WriteBaseResolution(string outDir, BaseResolutionDto dto)
    {
        File.WriteAllText(
            Path.Combine(outDir, "base-resolution.json"),
            JsonUtility.ToJson(dto, true));

        return dto;
    }

    // ── 리그 스키마 ──────────────────────────────────────────────
    //
    // 이 단계의 핵심: 빌더 로직을 전사하지 않고 실제로 세워서 읽는다.
    // BindRefsFromRoot까지 태우는 것도 의도다 — 런타임과 같은 경로(그래프 검증·복구)를
    // 지난 뒤의 값이어야 재생과 같은 값이다.

    private static void ExportRigSchemas(
        string outDir, BaseResolutionDto baseResolution, List<string> warnings)
    {
        RectTransform characterPrefab = ResolveCharacterRigPrefab(warnings);

        // 리그가 딛고 설 임시 부모: 기준 해상도 크기, 가운데 pivot.
        // 코어의 RectSpace(BaseResolution, Vec2.Half)와 같은 공간이다 —
        // 이 사실이 capturedUnderParentSize와 함께 schema.md에 남아야 한다.
        GameObject stageGo = new(ExportStageName, typeof(RectTransform));
        RectTransform stage = (RectTransform)stageGo.transform;
        stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
        stage.pivot = new Vector2(0.5f, 0.5f);
        stage.sizeDelta = baseResolution.referenceResolution;

        RigSchemasDto dump = new()
        {
            capturedUnderParentSize = baseResolution.referenceResolution,
        };

        try
        {
            // Character — 배경도 이 리그다(캐스팅하지 않은 슬롯).
            {
                CharacterRigBuilder builder = new();
                RectTransform root = builder.BuildCharacterRigRoot(characterPrefab);
                root.SetParent(stage, false);
                builder.BindRefsFromRoot(root, "", out _);

                dump.rigs.Add(CaptureRig(
                    "character", AssetPathOf(characterPrefab), root,
                    CharacterSchemaNodes(), warnings));

                Object.DestroyImmediate(root.gameObject);
            }

            // ScreenEffect — 부트스트랩에 프리팹 배선이 없다.
            // 스키마 베이크가 곧 런타임 경로라 프리팹 없이 세우는 것이 맞다.
            {
                ScreenEffectRigBuilder builder = new();
                RectTransform root = builder.BuildRigRoot();
                root.SetParent(stage, false);
                builder.BindRefsFromRoot(root, out _);

                dump.rigs.Add(CaptureRig(
                    "screenEffect", null, root,
                    ScreenEffectSchemaNodes(), warnings));

                Object.DestroyImmediate(root.gameObject);
            }

            // Emoji — 틀의 견본(로케이터 · 오프셋 · 리그 하나). 프리팹이 없다.
            // 이모지에 리그가 몇 개 서는가는 이모지의 구성(툴)이 정한다 — 리그마다 되풀이되는 노드는
            // repeatsPerRig로 표시한다. 루트(__root)는 로케이터다.
            {
                EmojiRigBuilder builder = new();
                EmojiRefs emoji = builder.BuildTemplate(stage);

                RigDto rig = CaptureRig(
                    EmojiRigSchema.RigKind, null, emoji.Emoji_Locator,
                    EmojiSchemaNodes(), warnings);

                MarkEmojiRepeats(rig);
                dump.rigs.Add(rig);

                Object.DestroyImmediate(emoji.Emoji_Locator.gameObject);
            }

            // Camera — 무대마다 하나씩 서는 카메라 리그의 견본. 프리팹이 없다.
            // 루트(__root)는 Camera_Root다. 무대 키 없이 세워 노드 이름이 스키마 id 그대로다.
            // 흔들림 클립(motions.json의 rig: "camera")이 이 스키마로 검증된다.
            {
                CameraRigRefs camera = new CameraRigBuilder().Build(stage, "");

                dump.rigs.Add(CaptureRig(
                    CameraRigSchema.RigKind, null, camera.Root,
                    CameraSchemaNodes(), warnings));

                Object.DestroyImmediate(camera.Root.gameObject);
            }
        }
        finally
        {
            // 중간에 터져도 무대를 더럽게 남기지 않는다.
            Object.DestroyImmediate(stageGo);
        }

        File.WriteAllText(
            Path.Combine(outDir, "rig-schemas.json"),
            JsonUtility.ToJson(dump, true));
    }

    /// <summary>
    /// 부트스트랩이 실제로 쓰는 프리팹을 그대로 꺼낸다 — 씬에서 IRigPrefabSource를 내주는 쪽을 찾는다
    /// (예제에서는 SampleBootstrap). 못 찾으면 프리팹 없이 세우되 — 런타임과 다를 수 있으므로 경고한다.
    /// </summary>
    private static RectTransform ResolveCharacterRigPrefab(List<string> warnings)
    {
        IRigPrefabSource source = FindInScene<IRigPrefabSource>();

        if (source == null)
        {
            warnings.Add(
                "리그 프리팹을 내주는 컴포넌트(IRigPrefabSource)를 씬에서 찾지 못했다. " +
                "리그를 프리팹 없이(스키마 베이크) 세웠다 — 런타임과 다를 수 있다.");

            return null;
        }

        return source.CharacterRigPrefab;
    }

    /// <summary>열린 씬에서 본체 계약을 구현한 첫 컴포넌트를 찾는다. 비활성 오브젝트도 본다.</summary>
    private static T FindInScene<T>() where T : class
    {
        MonoBehaviour[] behaviours = Object.FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour is T found)
                return found;
        }

        return null;
    }

    private static RigDto CaptureRig(
        string rigKind,
        string sourcePrefabPath,
        RectTransform root,
        List<(string id, string parent)> schemaNodes,
        List<string> warnings)
    {
        RigDto rig = new()
        {
            rigKind = rigKind,
            sourcePrefab = sourcePrefabPath,
        };

        // 루트 자체도 담는다 — 스키마의 Parent=null 노드는 루트의 자식이다.
        rig.nodes.Add(CaptureNode(RootNodeId, null, root));

        foreach ((string id, string parent) in schemaNodes)
        {
            RectTransform rect = FindByName(root, id);

            if (rect == null)
            {
                warnings.Add($"{rigKind}: 노드 '{id}'를 세운 리그에서 찾지 못했다. 건너뛰었다.");
                continue;
            }

            rig.nodes.Add(CaptureNode(id, parent ?? RootNodeId, rect));
        }

        return rig;
    }

    /// <summary>
    /// 노드 필드는 코어 RectNodeState와 1:1이다. measuredRectSize만 예외 —
    /// 캡처 시점의 파생값이라 재현 입력이 아니라 검산용이다.
    /// </summary>
    private static RigNodeDto CaptureNode(string id, string parent, RectTransform rect)
    {
        // 가시성 축: 스폰 직후의 alpha. 초상·이모지 루트는 0으로 태어난다.
        // canvasGroupAlpha만 두면 안 된다 — JsonUtility는 "없는 필드"를 0으로 채우므로
        // 구덤프를 읽을 때 "CanvasGroup이 없다"와 "alpha가 0이다"가 구분되지 않는다.
        // bool 게이트를 함께 두면 구덤프는 false로 안전하게 떨어진다.
        bool hasCanvasGroup = rect.TryGetComponent(out CanvasGroup canvasGroup);

        return new RigNodeDto
        {
            id = id,
            parent = parent,
            anchoredPosition = rect.anchoredPosition,
            anchorMin = rect.anchorMin,
            anchorMax = rect.anchorMax,
            pivot = rect.pivot,
            sizeDelta = rect.sizeDelta,
            localScale = rect.localScale,
            localEulerAngles = rect.localEulerAngles,
            measuredRectSize = rect.rect.size,
            hasCanvasGroup = hasCanvasGroup,
            canvasGroupAlpha = hasCanvasGroup ? canvasGroup.alpha : 1f,
        };
    }

    // 스키마 → (id, parent) 목록. 리그마다 enum 타입이 달라 공통 인터페이스가 없으므로
    // 여기서 한 번씩 문자열로 평탄화한다.

    private static List<(string, string)> CharacterSchemaNodes()
    {
        List<(string, string)> nodes = new(CharacterRigSchema.Nodes.Length);

        foreach (CharacterRigSchema.NodeDef n in CharacterRigSchema.Nodes)
            nodes.Add((n.Id.ToString(), n.Parent?.ToString()));

        return nodes;
    }

    private static List<(string, string)> ScreenEffectSchemaNodes()
    {
        List<(string, string)> nodes = new(ScreenEffectRigSchema.Nodes.Length);

        foreach (ScreenEffectRigSchema.NodeDef n in ScreenEffectRigSchema.Nodes)
            nodes.Add((n.Id.ToString(), n.Parent?.ToString()));

        return nodes;
    }

    /// <summary>로케이터는 루트(__root)로 담기므로 뺀다 — 그 밑의 노드만 낸다.</summary>
    private static List<(string, string)> EmojiSchemaNodes()
    {
        List<(string, string)> nodes = new(EmojiRigSchema.Nodes.Length);

        foreach (EmojiRigSchema.NodeDef n in EmojiRigSchema.Nodes)
        {
            if (n.Id == EmojiRigSchema.Refs.Emoji_Locator)
                continue;

            string parent = n.Parent == EmojiRigSchema.Refs.Emoji_Locator ? null : n.Parent?.ToString();
            nodes.Add((n.Id.ToString(), parent));
        }

        return nodes;
    }

    /// <summary>Camera_Root는 루트(__root)로 담기므로 뺀다 — 그 밑의 노드만 낸다.</summary>
    private static List<(string, string)> CameraSchemaNodes()
    {
        List<(string, string)> nodes = new(CameraRigSchema.Nodes.Length);

        foreach (CameraRigSchema.NodeDef n in CameraRigSchema.Nodes)
        {
            if (n.Id == CameraRigNode.Camera_Root)
                continue;

            string parent = n.Parent == CameraRigNode.Camera_Root ? null : n.Parent?.ToString();
            nodes.Add((n.Id.ToString(), parent));
        }

        return nodes;
    }

    private static void MarkEmojiRepeats(RigDto rig)
    {
        foreach (RigNodeDto node in rig.nodes)
        {
            if (!System.Enum.TryParse(node.id, out EmojiRigSchema.Refs id))
                continue;

            node.repeatsPerRig = EmojiRigSchema.Get(id).Repeat == EmojiRigSchema.Repeat.PerRig;
        }
    }

    // ── DBSO 프리셋 ──────────────────────────────────────────────────
    //
    // 유니티 직렬화 그대로 낸다 — 필드를 골라 재조립하면 전사 실수가 들어올 자리가 생긴다.
    // 코어 DTO가 이 래퍼 모양({"MonoBehaviour": {...}})을 그대로 받는다.

    private static void ExportPresets(string outDir, List<string> warnings)
    {
        foreach ((string group, string path) in PresetAssets)
        {
            ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);

            if (asset == null)
            {
                warnings.Add($"프리셋 '{group}': {path} 를 찾지 못했다. 건너뛰었다.");
                continue;
            }

            string json = EditorJsonUtility.ToJson(asset, true);

            // 에셋 참조는 instanceID로 직렬화된다 — 이 덤프만으로는 해석할 수 없는 값이다.
            if (json.Contains("\"instanceID\""))
            {
                warnings.Add(
                    $"프리셋 '{group}': 에셋 참조 필드(instanceID)가 들어 있다. " +
                    "그 필드는 이 덤프만으로 해석할 수 없다 — schema.md의 해당 절 참조.");
            }

            File.WriteAllText(Path.Combine(outDir, "presets", $"{group}.json"), json);
        }

        ExportCharacterPresets(outDir, warnings);
    }

    // 인물의 배율 · 자리(role-anchor)와 이모지의 자리(emoji-locator) — 에셋이 아니라 견본 프로젝트의 character.json에서 짓는다
    // (sample-project/assets/portraits/<인물>/character.json — ProjectCharacters). 내는 파일의 꼴은 에셋을 냈을 때와 같다.
    private static void ExportCharacterPresets(string outDir, List<string> warnings)
    {
        RoleAnchorTuningDBSO anchors = ScriptableObject.CreateInstance<RoleAnchorTuningDBSO>();
        EmojiLocatorTuningDBSO emojiLocators = ScriptableObject.CreateInstance<EmojiLocatorTuningDBSO>();

        try
        {
            anchors.name = "RoleAnchorTuningDB";
            emojiLocators.name = "EmojiLocatorTuningDB";

            string portraits = Path.Combine(SampleAssetsFolder(), ProjectPictures.PortraitsFolder);

            foreach (string problem in ProjectCharacters.Fill(portraits, anchors, emojiLocators))
                warnings.Add($"인물의 설정: {problem}");

            File.WriteAllText(Path.Combine(outDir, "presets", "role-anchor.json"), EditorJsonUtility.ToJson(anchors, true));
            File.WriteAllText(Path.Combine(outDir, "presets", "emoji-locator.json"), EditorJsonUtility.ToJson(emojiLocators, true));
        }
        finally
        {
            Object.DestroyImmediate(anchors);
            Object.DestroyImmediate(emojiLocators);
        }
    }

    // ── 층 프로필 ────────────────────────────────────────────────────
    //
    // 슬롯의 깊이(level 눈금)가 샷에 반응하는 곡선. 에셋이 아니라 코어의 기본 표본(DefaultByLevel)이 원천이다 —
    // 세기(호스트의 depthResponseStrength)를 곱하기 전의 값이다. 에셋으로 옮기면 이 함수가 그 에셋을 읽게 바꾼다.
    private static void ExportLayerProfile(string outDir)
    {
        string json = JsonUtility.ToJson(Ked.Presentation.Core.LayerProfileCurve.DefaultByLevel.ToDto(), true);
        File.WriteAllText(Path.Combine(outDir, "presets", "layer-profile.json"), json);
    }

    // ── 초상 치수 ────────────────────────────────────────────────────
    //
    // 초상은 프로젝트의 assets/portraits/<인물>/<옷>/<표정>.png 다(PortraitResolver · ProjectPictures).
    // 견본 프로젝트(sample-project/assets/portraits)의 PNG 머리에서 크기만 읽는다 — 그림을 풀지 않는다.
    // 플레이어가 그리는 데에는 이 파일을 쓰지 않는다.
    //
    // 키는 폴더 이름 그대로 낸다(원칙: 값은 지금 값 그대로). 정규화 규칙(문자 소문자화 · 표정 2자리)은
    // 코어가 PortraitResolver와 같은 식으로 조회 시점에 적용한다 — 여기서 미리 접으면 규칙이 두 곳에 살게 된다.

    private static void ExportPortraitDimensions(string outDir, List<string> warnings)
    {
        string folder = Path.Combine(SampleAssetsFolder(), ProjectPictures.PortraitsFolder);
        PortraitDimensionsDto dto = new() { sourceAsset = SampleAssetsPath + "/" + ProjectPictures.PortraitsFolder };

        string[] files = Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*" + ProjectPictures.PictureExtension, SearchOption.AllDirectories)
            : Array.Empty<string>();

        if (files.Length == 0)
            warnings.Add($"초상 치수: {dto.sourceAsset} 에 그림이 없다. 빈 덤프를 냈다 — 초상 사이징 폴드가 전부 Unhandled가 된다.");

        Array.Sort(files, StringComparer.Ordinal);

        foreach (string file in files)
        {
            string relative = file.Substring(folder.Length).TrimStart('\\', '/').Replace('\\', '/');
            string[] parts = relative.Split('/');

            // 규칙은 <인물>/<옷>/<표정>.png 하나다 — 플레이어도 규칙 밖의 파일을 넘어간다.
            if (parts.Length != 3)
            {
                warnings.Add($"초상 치수: 초상의 규칙 밖이라 건너뛰었다 ({relative}).");
                continue;
            }

            if (!TryReadPngSize(file, out int width, out int height))
            {
                warnings.Add($"초상 치수: '{relative}'를 PNG로 읽을 수 없다. 건너뛰었다.");
                continue;
            }

            dto.entries.Add(new PortraitDimensionDto
            {
                character = parts[0],
                variant = parts[1],
                emotion = Path.GetFileNameWithoutExtension(parts[2]),
                width = width,
                height = height,
            });
        }

        WritePortraitDimensions(outDir, dto);
    }

    private static void WritePortraitDimensions(string outDir, PortraitDimensionsDto dto)
    {
        File.WriteAllText(
            Path.Combine(outDir, "portrait-dimensions.json"),
            JsonUtility.ToJson(dto, true));
    }

    // ── 배경 치수 ────────────────────────────────────────────────────
    //
    // 배경은 캐스팅하지 않은 캐릭터 슬롯이다(StageReducer.Background.cs). 사이징은 초상과 같지만
    // 크기의 출처가 다르다 — `bg_sprite`의 키 하나로 프로젝트의 assets/backgrounds/{키}.png를 연다(ProjectPictures).
    // 키는 backgrounds/ 아래 **상대 경로, 확장자 없이**. 하위 폴더(ep1/hall)도 그대로 키가 된다.
    // 그림은 견본 프로젝트(sample-project/assets)에서 읽는다 — 플레이어가 그리는 데에는 이 파일을 쓰지 않는다.

    private static void ExportBackgroundDimensions(string outDir, List<string> warnings)
    {
        string folder = Path.Combine(SampleAssetsFolder(), ProjectPictures.BackgroundsFolder);
        BackgroundDimensionsDto dto = new() { sourceFolder = SampleAssetsPath + "/" + ProjectPictures.BackgroundsFolder };

        string[] files = Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*" + ProjectPictures.PictureExtension, SearchOption.AllDirectories)
            : Array.Empty<string>();

        if (files.Length == 0)
        {
            warnings.Add(
                $"배경 치수: {dto.sourceFolder} 에 그림이 없다. 빈 덤프를 냈다 — " +
                "배경 사이징 폴드가 전부 Unhandled가 된다.");
        }

        // 키는 대소문자를 가리지 않는다 — 대소문자만 다른 두 파일은 같은 키로 부딪친다.
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (string file in files)
        {
            string relative = file.Substring(folder.Length).TrimStart('\\', '/').Replace('\\', '/');
            string key = relative.Substring(0, relative.Length - ProjectPictures.PictureExtension.Length);

            if (!seen.Add(key))
            {
                warnings.Add($"배경 치수: 키 '{key}'가 겹친다(대소문자만 다른 파일). 첫 것만 냈다.");
                continue;
            }

            if (!TryReadPngSize(file, out int width, out int height))
            {
                warnings.Add($"배경 치수: '{key}'를 PNG로 읽을 수 없다. 건너뛰었다.");
                continue;
            }

            dto.entries.Add(new BackgroundDimensionDto
            {
                key = key,
                width = width,
                height = height,
            });
        }

        dto.entries.Sort((a, b) => string.CompareOrdinal(a.key, b.key));

        File.WriteAllText(
            Path.Combine(outDir, "background-dimensions.json"),
            JsonUtility.ToJson(dto, true));
    }

    // 견본 프로젝트의 그림 폴더 — 유니티 프로젝트의 뿌리(Assets의 부모)에서 잰다.
    private const string SampleAssetsPath = "sample-project/" + ProjectPictures.AssetsFolderName;

    private static string SampleAssetsFolder()
        => Path.Combine(Path.GetDirectoryName(Application.dataPath)!, SampleAssetsPath);

    // PNG의 픽셀 크기 — 머리(IHDR)의 넓이 · 높이만 읽는다(그림을 풀지 않는다). PNG가 아니면 false.
    private static bool TryReadPngSize(string path, out int width, out int height)
    {
        width = 0;
        height = 0;

        byte[] head = new byte[24];

        using (FileStream stream = File.OpenRead(path))
        {
            if (stream.Read(head, 0, head.Length) < head.Length)
                return false;
        }

        // 8바이트 서명 · IHDR 길이(4) · "IHDR"(4) 다음이 넓이(4) · 높이(4) — 큰 쪽이 먼저다.
        if (head[0] != 0x89 || head[1] != 'P' || head[2] != 'N' || head[3] != 'G'
            || head[12] != 'I' || head[13] != 'H' || head[14] != 'D' || head[15] != 'R')
            return false;

        width = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
        height = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
        return width > 0 && height > 0;
    }

    // ── 보고서 ───────────────────────────────────────────────────────

    private static void WriteReport(string outDir, List<string> warnings)
    {
        ReportDto report = new()
        {
            exportedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            unityVersion = Application.unityVersion,
            scenePath = ScenePath,
            warnings = warnings,
            knownButNotExported = new List<string>(KnownButOutOfScope),
        };

        File.WriteAllText(
            Path.Combine(outDir, "export-report.json"),
            JsonUtility.ToJson(report, true));

        foreach (string warning in warnings)
            Debug.LogWarning($"[PresentationTuningExporter] {warning}");
    }

    // ── helper ───────────────────────────────────────────────────────

    private static string AssetPathOf(RectTransform prefab)
        => prefab == null ? null : AssetDatabase.GetAssetPath(prefab);

    /// <summary>
    /// rolePrefix 없이 세웠으므로 오브젝트 이름이 곧 스키마 id다.
    /// (role prefix가 붙는 경로는 이 덤프의 관심사가 아니다 — 코어는 논리 키로 잇는다)
    /// </summary>
    private static RectTransform FindByName(Transform root, string name)
    {
        if (root.name == name)
            return root as RectTransform;

        for (int i = 0; i < root.childCount; i++)
        {
            RectTransform found = FindByName(root.GetChild(i), name);

            if (found != null)
                return found;
        }

        return null;
    }

    // ── DTO (JsonUtility 직렬화 대상) ─────────────────────────────────
    //
    // 이 모양이 코어 Tuning 타입의 모양이 된다. 필드 이름을 바꾸면 코어가 덤프를 못 읽는다.

    [Serializable]
    private sealed class BaseResolutionDto
    {
        public string canvasName;
        public string uiScaleMode;
        public Vector2 referenceResolution;
        public float matchWidthOrHeight;
    }

    [Serializable]
    private sealed class RigSchemasDto
    {
        public Vector2 capturedUnderParentSize;
        public List<RigDto> rigs = new();
    }

    [Serializable]
    private sealed class RigDto
    {
        public string rigKind;
        public string sourcePrefab;
        public List<RigNodeDto> nodes = new();
    }

    [Serializable]
    private sealed class RigNodeDto
    {
        public string id;
        public string parent;
        public Vector2 anchoredPosition;
        public Vector2 anchorMin;
        public Vector2 anchorMax;
        public Vector2 pivot;
        public Vector2 sizeDelta;
        public Vector3 localScale;
        public Vector3 localEulerAngles;
        public Vector2 measuredRectSize;

        // 가시성 축. hasCanvasGroup이 bool 게이트다 — 위 CaptureNode 주석 참조.
        public bool hasCanvasGroup;
        public float canvasGroupAlpha;

        // 이모지 리그의 틀에서만 참 — 이모지 안의 리그마다 되풀이되는 노드다.
        public bool repeatsPerRig;
    }

    [Serializable]
    private sealed class BackgroundDimensionsDto
    {
        public string sourceFolder;
        public List<BackgroundDimensionDto> entries = new();
    }

    [Serializable]
    private sealed class BackgroundDimensionDto
    {
        // assets/backgrounds/ 아래 상대 경로(확장자 없음) = bg_sprite가 쓰는 키.
        public string key;
        public float width;
        public float height;
    }

    [Serializable]
    private sealed class PortraitDimensionsDto
    {
        public string sourceAsset;
        public List<PortraitDimensionDto> entries = new();
    }

    [Serializable]
    private sealed class PortraitDimensionDto
    {
        public string character;
        public string variant;
        public string emotion;

        // PNG의 픽셀 크기 = 그림 노드의 크기(캔버스 기준 px). 초상은 원본 픽셀 크기 그대로 그린다.
        public float width;
        public float height;
    }

    [Serializable]
    private sealed class ReportDto
    {
        public string exportedAtUtc;
        public string unityVersion;
        public string scenePath;
        public List<string> warnings = new();
        public List<string> knownButNotExported = new();
    }
}