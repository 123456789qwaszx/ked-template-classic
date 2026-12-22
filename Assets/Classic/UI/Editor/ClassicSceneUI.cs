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
            using var hostData = new SerializedObject(host);
            var property = hostData.FindProperty("controls");
            var end = property.GetEndProperty();
            var assigned = new HashSet<Object>();
            while (property.NextVisible(true) && !SerializedProperty.EqualContents(property, end))
            {
                if (property.isArray && property.arraySize == 0)
                    problems.Add($"빈 목록 {property.propertyPath}");
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                var target = property.objectReferenceValue;
                var node = target is Component component ? component.gameObject : target as GameObject;
                if (node == null || !node.transform.IsChildOf(host.transform))
                    problems.Add($"보조 UI 연결 누락 {property.propertyPath}");
                else if (!assigned.Add(target))
                    problems.Add($"보조 UI 연결 중복 {property.propertyPath}");
                else if (target is UnityEngine.UI.Button && node.GetComponentInChildren<TMPro.TMP_Text>(true) == null)
                    problems.Add($"버튼 문구 누락 {property.propertyPath}");
                else if (target is TMPro.TMP_InputField input && (input.textViewport == null || input.textComponent == null))
                    problems.Add($"입력란 연결 누락 {property.propertyPath}");
            }

            var screens = host.CheckScreens(problems);
            foreach (var title in screens.OfType<TitleScreen>())
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(title.gameObject);
                if (source == null || AssetDatabase.GetAssetPath(source) != "Assets/Classic/UI/Screens/Title/Prefabs/TitleScreen.prefab")
                {
                    problems.Add("타이틀은 지정된 원본 프리팹의 인스턴스여야 합니다.");
                    continue;
                }
                foreach (var change in PrefabUtility.GetPropertyModifications(title.gameObject) ?? System.Array.Empty<PropertyModification>())
                {
                    if (change.target == source && change.propertyPath == "m_IsActive") continue;
                    if (change.target == source.transform && PrefabUtility.IsDefaultOverride(change)) continue;
                    problems.Add($"타이틀 씬 오버라이드를 원본 프리팹에서 정리하세요. {change.propertyPath}");
                }
            }
            foreach (var spec in host.Presentations)
                if (spec != null)
                    UIScreenValidation.CheckPresentation(spec, AssetDatabase.GetAssetPath(spec), problems, true);

            foreach (var type in TypeCache.GetTypesDerivedFrom<UIBase>())
            {
                if (type.Assembly != typeof(PlayScreen).Assembly || type.IsAbstract || type.ContainsGenericParameters)
                    continue;
                if ((typeof(IUIRoot).IsAssignableFrom(type) || typeof(IUIPanel).IsAssignableFrom(type) ||
                     typeof(IUIPage).IsAssignableFrom(type) || typeof(IUIOverlay).IsAssignableFrom(type)) &&
                    !screens.Exists(view => view.GetType() == type))
                    problems.Add($"캔버스에서 화면 누락 {type.Name}");
            }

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
