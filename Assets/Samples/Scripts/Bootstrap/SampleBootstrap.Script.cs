using System;
using System.Collections.Generic;
using UnityEngine;

// 대본 — 대본 에셋(.yarn 하나 = 장면 하나 — DialogueScriptImporter가 들인다)의 목록을 에피소드 재생기에 넘긴다
// (docs/PLAN_runtime-owns-script.md 4단계).
//   프로젝트 폴더를 읽는 길이면 디스크의 game/에서 .yarn을 읽어 대본 에셋으로 짓는다(SampleBootstrap.Project.cs) — 빌드한 플레이어는 이 길뿐이다.
//   에디터의 재생이 Project Folder를 비웠으면 대본 폴더(Assets/Dialogue)의 대본 에셋을 훑는다 — 스토리 챕터와 같은 길이다.
//   파일은 처음 필요할 때 장면마다 굽는다(ScriptCatalog).
//   재생 중에 파일이 바뀌면 그 파일만 다시 굽고 지금 줄을 다시 튼다 — 작가 자산 다시 읽기와 같은 길이다(아래 "대본 다시 굽기").
public partial class SampleBootstrap
{
    private const string ScriptTag = "[대본]";

    // 대본 목록 — 재생기와 다시 굽기가 같은 것을 쥔다.
    private ScriptCatalog _scripts;

    // 에피소드 재생기 — 재생 단위가 부르는 자리 · 넘김의 계약 · 에피소드의 소식 · 줄 찾기를 함께 든다.
    // 진행을 세운 뒤 조건이 읽을 스탯을 꽂는다(InstallProgression).
    private EpisodeScriptRunner _episodeScriptRunner;

    /// <summary>에피소드 재생기를 세운다 — 재생 단위가 부르는 것(IEpisodeNodeRunner)과 넘김의 계약(ILineAdvance)이 이것이다.</summary>
    private IEpisodeNodeRunner CreateEpisodeNodeRunner()
    {
        _scripts = new ScriptCatalog(CollectDialogueScripts());

        if (_scripts.FileCount == 0)
            Debug.LogError(ReadsProjectFolder
                ? $"{ScriptTag} 대본이 하나도 없다 — '{_gameFolder}'(하위 폴더 포함)에 .yarn이 없다."
                : $"{ScriptTag} 대본이 하나도 없다 — 대본 폴더({DialogueScriptAsset.DialogueFolder})에 .yarn을 둔다.");
        else
            Debug.Log($"{ScriptTag} 대본 {_scripts.FileCount}개 · 에피소드 {_scripts.EpisodeCount}개 — 장면을 열 때 그 파일을 굽는다.");

        EpisodeScriptRunner runner = new(_scripts, _lineHost, _commandBridge);
        _episodeScriptRunner = runner;
        _lineAdvance = runner;
        return runner;
    }

    // 대본 에셋. 프로젝트 폴더를 읽는 길이면 디스크의 game/에서 읽어 짓는다(SampleBootstrap.Project.cs).
    // 아니면 대본 폴더다 — 에디터에서는 폴더를 매번 훑는다(넣고 빼면 다음 재생에 바로 보인다).
    // 빌드한 플레이어는 여기까지 오지 않는다 — 프로젝트 폴더만 읽는다.
    private IReadOnlyList<DialogueScriptAsset> CollectDialogueScripts()
    {
        if (ReadsProjectFolder)
            return ReadProjectScripts();

#if UNITY_EDITOR
        if (TryFindDialogueScriptsInFolder(out List<DialogueScriptAsset> found, out _dialogueScriptPaths))
            return found;

        Debug.LogWarning($"{ScriptTag} 대본 폴더 '{DialogueScriptAsset.DialogueFolder}'가 프로젝트에 없다.");
#endif
        return Array.Empty<DialogueScriptAsset>();
    }

    // ── 대본 다시 굽기 ──────────────────────────────────────────────────────
    // 저작 툴(story-tools · 디렉터)이 저장한 대본을 재생을 멈추지 않고 본다. 작가 자산 다시 읽기(WatchAuthorAssets)가 같은 시각에 부른다.
    //   읽은 파일의 고친 시각을 본다 → 바뀐 파일을 다시 대본 에셋으로 만든다(에디터의 길은 유니티에 다시 들이게 해서,
    //   프로젝트 폴더의 길은 디스크의 글에서) → 그 파일만 다시 굽는다(ReplaceDialogueScript)
    //   → 굽지 못한 것이 있으면 옛 표를 지킨다(까닭을 콘솔에) → 바꿨으면 지금 줄을 다시 튼다(ReplayCurrentLine)
    // 재생 중에 새로 만든 파일: 에디터의 길은 다음 재생에 보이고, 프로젝트 폴더의 길은 목록을 다시 세운다(ScriptCatalog.Reset).

    // 대본 목록의 파일 하나를 새 에셋으로 바꾼다 — 그 파일만 다시 굽는다. 바꿨으면 true.
    private bool ReplaceDialogueScript(DialogueScriptAsset asset)
    {
        List<string> problems = new();

        if (!_scripts.Replace(asset, problems))
        {
            // 툴이 쓰는 도중의 파일일 수 있다 — 파일이 다시 바뀌면 다시 굽는다.
            Debug.LogError($"{ScriptTag} {asset.File} — 굽지 못해 옛 표를 그대로 쓴다:\n  " + string.Join("\n  ", problems), this);
            return false;
        }

        Debug.Log($"{ScriptTag} {asset.File}를 다시 구웠다 — 에피소드 {asset.EpisodeNames.Count}개 · 줄 {asset.LineIds.Count}개.", this);
        return true;
    }

#if UNITY_EDITOR
    // 대본 폴더(하위 폴더까지)의 대본 에셋 — 자리 순. '~'로 끝나는 폴더는 유니티가 들이지 않으므로 저절로 빠진다.
    private static bool TryFindDialogueScriptsInFolder(out List<DialogueScriptAsset> found, out List<string> paths)
    {
        found = new List<DialogueScriptAsset>();
        paths = new List<string>();

        if (!UnityEditor.AssetDatabase.IsValidFolder(DialogueScriptAsset.DialogueFolder))
            return false;

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets($"t:{nameof(DialogueScriptAsset)}", new[] { DialogueScriptAsset.DialogueFolder }))
            paths.Add(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));

        paths.Sort(StringComparer.Ordinal);

        foreach (string path in paths)
        {
            DialogueScriptAsset asset = UnityEditor.AssetDatabase.LoadAssetAtPath<DialogueScriptAsset>(path);

            if (asset != null)
                found.Add(asset);
        }

        return true;
    }

    // 재생을 시작할 때 훑은 대본 파일의 자리(유니티 프로젝트 안의 에셋 경로).
    private List<string> _dialogueScriptPaths = new();

    // 지금의 길(유니티 에셋)의 대본 다시 굽기 — 하나라도 다시 구워 바꿨으면 true.
    private bool ReloadChangedDialogueScripts()
    {
        if (_scripts == null)
            return false;

        bool replaced = false;

        foreach (string path in _dialogueScriptPaths)
        {
            if (!HasChangedOnDisk(path))
                continue;

            DialogueScriptAsset asset = UnityEditor.AssetDatabase.LoadAssetAtPath<DialogueScriptAsset>(path);

            if (asset == null)
            {
                Debug.LogError($"{ScriptTag} '{path}'를 다시 들이지 못했다 — 옛 표를 그대로 쓴다.", this);
                continue;
            }

            if (ReplaceDialogueScript(asset))
                replaced = true;
        }

        return replaced;
    }
#endif
}
