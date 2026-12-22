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

    [MenuItem("Tools/KED/Validate UI")]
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
            var overlays = host.GetComponentsInChildren<ClassicOverlay>(true);
            foreach (var overlay in overlays)
            {
                CheckPrefab(overlay, problems);
                using var data = new SerializedObject(overlay);
                var field = data.GetIterator();
                bool enter = true;
                while (field.NextVisible(enter))
                {
                    enter = false;
                    if (field.name != "m_Script") CheckFields(overlay, field.name, problems);
                }
            }
            const string units = "Assets/Classic/UI/Screens";
            var rules = new UIScreenUnits(units, "Assets/Classic/UI/Common", "Assets/Classic/UI/Fonts");
            rules.Audit(problems);
            UIScreenValidation.Run(new[] { units }, problems,
                UIScreenChecks.WidgetRefs | UIScreenChecks.PresentationIds);
            var screens = host.CheckScreens(problems);
            foreach (var view in screens)
            {
                CheckPrefab(view, problems);
                string key = UIViewKey.Of(view);
                string path = rules.PresentationPath(view.GetType(), key, null);
                var expected = AssetDatabase.LoadAssetAtPath<UIPresentationSpec>(path);
                if (expected == null || !host.Presentations.Contains(expected) || expected.presentationId != key)
                    problems.Add($"화면과 같은 폴더의 Presentation을 연결하세요. {path}");
                switch (view)
                {
                    case SaveSlotsPage _: CheckFields(view, "manageSlots", problems); break;
                    case CharactersPage _: CheckFields(view, "voices", problems); break;
                    case AudioSettingsPage _: CheckFields(view, "voiceOptions", problems); break;
                    case TextSettingsPage _: CheckFields(view, "instantText", problems); break;
                    case PlaybackSettingsPage _: CheckFields(view, "skipRead", problems); break;
                    case DisplaySettingsPage _:
                        CheckFields(view, "chooseSize", problems);
                        CheckFields(view, "shortcuts", problems);
                        break;
                    case CGPage _:
                    case AlbumPage _: CheckFields(view, "gallery", problems); break;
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
            report = UIScreenValidation.Report("[Classic]", $"화면 {screens.Count}개, 보조 화면 {overlays.Length}개, 참조 검사 {refs}개", problems);
            return problems.Count == 0;
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void CheckPrefab(MonoBehaviour view, List<string> problems)
    {
        var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(view.gameObject);
        var scriptPath = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(view));
        string expected = System.IO.Path.GetDirectoryName(scriptPath).Replace('\\', '/');
        if (view is ClassicOverlay)
            expected = expected + "/" + view.GetType().Name + ".prefab";
        else
            expected = expected.Substring(0, expected.LastIndexOf('/')) + "/Prefabs/" + view.GetType().Name + ".prefab";
        if (source == null || AssetDatabase.GetAssetPath(source) != expected)
        {
            problems.Add($"{view.name}의 원본 프리팹을 확인하세요. {expected}");
            return;
        }

        // 중첩된 페이지의 변경도 최상위 인스턴스에 함께 기록된다.
        if (PrefabUtility.GetOutermostPrefabInstanceRoot(view.gameObject) != view.gameObject) return;
        foreach (var change in PrefabUtility.GetPropertyModifications(view.gameObject) ?? System.Array.Empty<PropertyModification>())
        {
            if (change.target is GameObject go && change.propertyPath == "m_IsActive" && (go.GetComponent<UIBase>() != null || go.GetComponent<ClassicOverlay>() != null))
                continue;
            if (change.target is RectTransform rect && (rect.GetComponent<UIBase>() != null || rect.GetComponent<ClassicOverlay>() != null) &&
                (change.propertyPath.StartsWith("m_AnchoredPosition.") || PrefabUtility.IsDefaultOverride(change)))
                continue;
            Debug.LogWarning($"[Classic] {view.name}에 씬 변경이 있습니다. 원본에 반영할 항목은 Overrides에서 Apply하세요. {change.propertyPath}", view);
            break;
        }
    }

    private static void CheckFields(Component owner, string field, List<string> problems)
    {
        using var data = new SerializedObject(owner);
        var property = data.FindProperty(field);
        if (property == null)
        {
            problems.Add($"{owner.name}에 {field} 필드가 없습니다.");
            return;
        }
        var end = property.GetEndProperty();
        var assigned = new HashSet<Object>();
        do
        {
            string path = $"{owner.name}.{property.propertyPath}";
            if (property.isArray && property.arraySize == 0) problems.Add($"빈 목록 {path}");
            if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
            var target = property.objectReferenceValue;
            var node = target is Component component ? component.gameObject : target as GameObject;
            if (node == null || !node.transform.IsChildOf(owner.transform))
                problems.Add($"보조 UI 연결 누락 {path}");
            else if (!assigned.Add(target))
                problems.Add($"보조 UI 연결 중복 {path}");
            else if (target is UnityEngine.UI.Button && node.GetComponentInChildren<TMPro.TMP_Text>(true) == null)
                problems.Add($"버튼 문구 누락 {path}");
            else if (target is TMPro.TMP_InputField input && (input.textViewport == null || input.textComponent == null))
                problems.Add($"입력란 연결 누락 {path}");
        } while (property.NextVisible(true) && !SerializedProperty.EqualContents(property, end));
    }
}
