using System.Collections.Generic;
using System.Linq;
using Ked.Samples.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>편집 중인 Classic 씬 또는 빌드할 씬의 화면과 프레젠테이션 연결을 검사한다.</summary>
public static class ClassicSceneUI
{
    public const string ScenePath = "Assets/Classic/Scenes/Classic.unity";

    [MenuItem("Tools/Classic/Validate Scene UI")]
    public static void Check()
    {
        if (Validate(out string report)) Debug.Log(report);
        else Debug.LogError(report);
    }

    public static bool Validate(out string report)
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = !scene.isLoaded;
        if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var problems = new List<string>();
            var roots = scene.GetRootGameObjects();
            var hosts = roots.SelectMany(r => r.GetComponentsInChildren<KedUIHost>(true)).ToArray();
            var games = roots.SelectMany(r => r.GetComponentsInChildren<ClassicBootstrap>(true)).ToArray();
            if (hosts.Length != 1 || games.Length != 1)
            {
                report = $"[Classic] KedUIHost와 ClassicBootstrap이 하나씩 필요합니다. 현재 {hosts.Length}개, {games.Length}개입니다.";
                return false;
            }

            var host = hosts[0];
            if (!host.enabled || !host.gameObject.activeInHierarchy)
                problems.Add("KedUICanvas와 KedUIHost를 활성화하세요.");
            if (!games[0].enabled || !games[0].gameObject.activeInHierarchy)
                problems.Add("ClassicBootstrap과 해당 GameObject를 활성화하세요.");
            using var game = new SerializedObject(games[0]);
            if (game.FindProperty("_kedUI").objectReferenceValue != host)
                problems.Add("ClassicBootstrap의 UI 참조가 KedUIHost와 일치하지 않습니다.");
            using var data = new SerializedObject(host);
            foreach (string field in new[] { "rootLayer", "panelLayer", "overlayLayer", "optionItemTemplate" })
            {
                if (data.FindProperty(field).objectReferenceValue is not Component item ||
                    !item.transform.IsChildOf(host.transform))
                    problems.Add($"KedUICanvas의 하위 오브젝트를 연결하세요. {field}");
            }

            var keys = new HashSet<string>();
            var specs = data.FindProperty("presentations");
            for (int i = 0; i < specs.arraySize; i++)
            {
                if (specs.GetArrayElementAtIndex(i).objectReferenceValue is not UIPresentationSpec spec)
                {
                    problems.Add($"Presentation {i}번 참조가 비어 있습니다.");
                    continue;
                }
                UIScreenValidation.CheckPresentation(spec, AssetDatabase.GetAssetPath(spec), problems, true);
                if (!keys.Add(spec.presentationId)) problems.Add($"중복된 Presentation {spec.presentationId}");
            }

            var screens = new HashSet<string>();
            foreach (var view in host.GetComponentsInChildren<UIBase>(true))
            {
                if (view is not (IUIRoot or IUIPanel or IUIPage or IUIOverlay)) continue;
                string key = UIViewKey.Of(view);
                if (!screens.Add(key)) problems.Add($"중복된 화면 {key}");
                if (!keys.Contains(key)) problems.Add($"Presentation 연결 누락 {key}");
            }
            foreach (string key in keys.Except(screens)) problems.Add($"화면 누락 {key}");
            foreach (string key in new[] { UIViewKey.Of(typeof(TitleScreen)), UIViewKey.Of(typeof(PlayScreen)) })
                if (!screens.Contains(key)) problems.Add($"필수 화면 누락 {key}");

            int refs = UIScreenValidation.CheckRefs(host.gameObject, problems, true);
            report = UIScreenValidation.Report("[Classic]", $"화면 {screens.Count}개, 참조 검사 {refs}개", problems);
            return problems.Count == 0;
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
