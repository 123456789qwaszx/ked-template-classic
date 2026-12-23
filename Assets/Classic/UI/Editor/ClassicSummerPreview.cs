using System;
using Ked.Samples.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class ClassicSummerPreview
{
    private const string Menu = "Ked/Classic/여름 주파수 UI 견본 열기";
    private const string Kit = "Assets/Classic/UI/Common/Summer/";
    private const string BoardName = "Classic UI · 여름 주파수 (견본)";
    private static readonly Color32 Navy = new(10, 40, 85, 255);
    private static readonly Color32 Blue = new(7, 95, 164, 255);
    private static readonly Color32 Cyan = new(42, 218, 239, 255);
    private static readonly Color32 Mist = new(234, 246, 255, 255);

    [MenuItem(Menu, true)]
    private static bool CanOpen() =>
        !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer &&
        PrefabStageUtility.GetCurrentPrefabStage() == null;

    [MenuItem(Menu)]
    private static void Open()
    {
        if (!CanOpen()) return;
        for (var i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || !string.IsNullOrEmpty(scene.path)) continue;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != BoardName || !root.CompareTag("EditorOnly")) continue;
                Focus(root);
                return;
            }
        }

        var previous = SceneManager.GetActiveScene();
        var preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject board;
        try
        {
            if (!SceneManager.SetActiveScene(preview))
                throw new InvalidOperationException("UI 견본용 장면을 활성화할 수 없습니다.");

            board = new GameObject(BoardName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            board.tag = "EditorOnly";
            board.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var canvas = (RectTransform)board.transform;
            canvas.sizeDelta = new Vector2(1600, 900);
            canvas.position = new Vector3(30000, 0, 0);
            var scaler = board.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = canvas.sizeDelta;
            Build(canvas);

            // 스크립트를 다시 불러와도 견본의 배치와 상태가 유지되도록 인스턴스에만 기록한다.
            foreach (var part in board.GetComponentsInChildren<Component>(true))
            {
                if (!part || !PrefabUtility.IsPartOfPrefabInstance(part)) continue;
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                if (part is Transform) PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
            }
        }
        catch
        {
            EditorSceneManager.CloseScene(preview, true);
            throw;
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
        Focus(board);
    }

    private static void Focus(GameObject board)
    {
        Selection.activeGameObject = board;
        var view = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
        view.Focus();
        view.Frame(new Bounds(board.transform.position, new Vector3(1600, 900, 1)), true);
    }

    private static void Build(RectTransform canvas)
    {
        Fill(canvas, "Background", Mist, 0, 0, 1600, 900);
        Fill(canvas, "Header", Navy, 0, 0, 1600, 88);
        Fill(canvas, "Accent", Cyan, 0, 84, 1600, 4);
        Text(canvas, "TitleText", "여름 주파수", Color.white, 64, 14, 240, 56);
        Text(canvas, "CaptionText", "화면 구성 요소", Cyan, 308, 24, 300, 40);
        Text(canvas, "CaptionText", "에디터 전용   ·   1600 × 900", Mist, 1290, 24, 276, 40);

        Text(canvas, "BodyText", "버튼과 선택 상태", Navy, 64, 104, 500, 46);
        Button(canvas, "PrimaryButton", "이어하기", 64);
        Button(canvas, "SecondaryButton", "뒤로", 367);
        Button(canvas, "DangerButton", "삭제", 670);
        var tab = Button(canvas, "TabButton", "불러오기", 973);
        tab.SetSelectedLook(true);
        tab.OnSelect(null);
        Button(canvas, "PrimaryButton", "저장 불가", 1276).SetInteractable(false);

        var panel = Prefab(canvas, "Panel", 64, 266, 580, 280);
        var content = (RectTransform)panel.Find("Content");
        Text(content, "BodyText", "글자 크기", Navy, 0, 10, 166, 48);
        Prefab(content, "Slider", 166, 10, 350, 48);
        Fill(content, "Divider", Mist, 0, 84, 516, 2);
        Text(content, "BodyText", "대사 즉시 표시", Navy, 0, 112, 390, 48);
        Prefab(content, "Toggle", 436, 113, 80, 46);

        Fill(canvas, "TypeBackground", Color.white, 688, 266, 848, 280);
        Text(canvas, "CaptionText", "제목  36", Blue, 724, 283, 150, 54);
        Text(canvas, "TitleText", "등대 방송실", Navy, 884, 283, 626, 54);
        Text(canvas, "CaptionText", "본문  26", Blue, 724, 346, 150, 44);
        Text(canvas, "BodyText", "내일도 같은 시간에 라디오를 켜 줄래?", Navy, 884, 346, 626, 44);
        Text(canvas, "CaptionText", "안내  19", Blue, 724, 398, 150, 42);
        Text(canvas, "CaptionText", "자동 진행 대기  1.5초", Navy, 884, 398, 626, 42);
        Fill(canvas, "Divider", Mist, 724, 453, 776, 2);
        Text(canvas, "CaptionText", "동작 아이콘", Blue, 724, 476, 150, 44);
        string[] icons = { "save", "load", "left", "right", "back", "close", "reset" };
        for (var i = 0; i < icons.Length; i++)
        {
            var icon = Fill(canvas, icons[i], Navy, 884 + i * 94, 480, 36, 36);
            icon.sprite = Load<Sprite>("Icons/" + icons[i] + ".png");
            icon.preserveAspect = true;
        }

        Fill(canvas, "DialogueBackground", Navy, 0, 590, 1600, 310);
        Fill(canvas, "Accent", Cyan, 64, 622, 6, 28);
        Text(canvas, "BodyText", "이름표와 대사창", Color.white, 88, 612, 500, 48);
        Prefab(canvas, "Dialogue", 220, 672, 1160, 182);
    }

    private static KedButton Button(RectTransform parent, string asset, string label, float x)
    {
        var button = Prefab(parent, asset, x, 164, 260, 60).GetComponent<KedButton>();
        button.SetLabel(label);
        return button;
    }

    private static void Text(RectTransform parent, string asset, string value, Color color,
        float x, float y, float width, float height)
    {
        var text = Prefab(parent, asset, x, y, width, height).GetComponent<TMP_Text>();
        text.text = value;
        text.color = color;
    }

    private static Image Fill(RectTransform parent, string name, Color color,
        float x, float y, float width, float height)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        Place((RectTransform)obj.transform, parent, x, y, width, height);
        var image = obj.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    private static RectTransform Prefab(RectTransform parent, string name,
        float x, float y, float width, float height)
    {
        var asset = Load<GameObject>("Prefabs/" + name + ".prefab");
        var obj = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent.gameObject.scene);
        var rect = (RectTransform)obj.transform;
        Place(rect, parent, x, y, width, height);
        return rect;
    }

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(Kit + path);
        if (!asset) throw new InvalidOperationException("UI 견본에 필요한 파일을 찾지 못했습니다. " + Kit + path);
        return asset;
    }

    private static void Place(RectTransform rect, RectTransform parent,
        float x, float y, float width, float height)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition3D = new Vector3(x, -y, 0);
        rect.sizeDelta = new Vector2(width, height);
    }
}
