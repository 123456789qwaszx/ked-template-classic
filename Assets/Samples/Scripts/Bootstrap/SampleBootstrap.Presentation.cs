using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

// Classic이 선택한 씬과 화면, 외부 프로젝트의 자산을 공통 조립부에 전달한다.
public partial class SampleBootstrap
{
    private static string DialogueFolder => System.IO.Path.Combine(Application.dataPath, "Dialogue");

    private MotionLibrary _motions;
    private EmojiLibrary _emojis;
    private StageEquivalenceHarness _equivalenceHarness;
    private AssembledPresentation _presentation;

    // 미리보기와 대본 갱신이 실제 재생 중인 줄과 같은 기록을 읽는다.
    private LinePresentationFlow _linePresentationFlow => _presentation?.Runtime.LineFlow;
    private RollbackHistory _rollbackHistory => _presentation.Tools.RollbackHistory;
    private EpisodeScriptRunner _episodeScriptRunner => _presentation.Episodes;

    private PresentationRuntime AssemblePresentation()
    {
        CreateCharacterTables();
        TryLoadEmojis(out _emojis);
        TryLoadMotions(out _motions);
        LoadScriptCatalog();

        var bindings = new PresentationBindings
        {
            StageMount = stage.StageMount,
            ScreenEffectMount = stage.ScreenEffectMount,
            Audio = audioSystem,
            Executor = commandExecutor,
            Typewriter = ellipsisBreathTypewriter,
            AutoAdvance = autoAdvanceScheduler,
            Input = vnAdvanceInputPoller,

            View = _kedUI.Flow,
            DialogueBox = _kedUI.DialogueBox,
            Stack = _kedUI.Stack,
            Messenger = _kedUI.Messenger,
            Layouts = _kedUI.SurfaceLayoutDb,
            Speakers = speakerPolicyDb,

            Scripts = _scripts,
            Roles = _roleTuning,
            EmojiLocators = _emojiLocatorTuning,
            Motions = _motions,
            Emojis = _emojis,

            RigPrefab = rigPrefab,
            FocusTuning = characterFocusTuningDb,
            VisualFocus = characterVisualFocusPresetDb,
            DepthTuning = characterDepthTuning,
            DepthResponseStrength = depthResponseStrength,
            EmojiDefaultRootSpace = emojiDefaultRootSpace,
            PortraitFrame = portraitFramePreset,
            Popup = popupPreset,
            CutIn = cutInPreset,
            StageMask = stageMaskMotionPresetDb,
            Flash = screenFlashPresetDb,
            Noise = screenNoisePresetDb,
            Vignette = screenVignettePresetDb,
            Cover = screenCoverPresetDb,
        };

        if (screenFocusGridOverlay != null)
            bindings.StageReady = screenFocusGridOverlay.Initialize;

        if (enableEquivalenceHarness)
        {
            var harness = new GameObject("StageEquivalenceHarness");
            harness.transform.SetParent(transform, false);
            _equivalenceHarness = harness.AddComponent<StageEquivalenceHarness>();
        }

        _presentation = PresentationAssembler.Assemble(bindings, _equivalenceHarness,
            ReadsProjectFolder ? _gameFolder : DialogueFolder);
        BootstrapPlaybackTools();
        return _presentation.Runtime;
    }

    private void BootstrapPlaybackTools()
    {
        if (playbackTools == null)
            return;

        foreach (MonoBehaviour tool in playbackTools)
        {
            if (tool is IPlaybackToolHook hook)
                hook.OnPlaybackAssembled(_presentation.Tools);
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
        if (_presentation == null)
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
        _presentation.UseMotions(_motions);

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
        _presentation.UseEmojis(_emojis);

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
