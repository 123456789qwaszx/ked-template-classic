using System.IO;
using System.Linq;
using Ked.AssetKeys;
using Ked.Samples.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// overrideSprite는 직렬화되지 않는다. 씬과 프리팹 모두 같은 프로젝트의 그림을 표시한다.
[InitializeOnLoad]
internal static class ClassicTitlePreview
{
    private static Sprite _cover, _logo;
    private static Image _main, _extension, _brand;

    static ClassicTitlePreview()
    {
        PrefabStage.prefabStageOpened += _ => Request();
        PrefabStage.prefabStageClosing += _ => Request();
        EditorSceneManager.sceneOpened += (_, _) => Request();
        EditorSceneManager.sceneClosed += _ => Request();
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Clear();
            if (state == PlayModeStateChange.EnteredEditMode) Request();
        };
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        Request();
    }

    private static void Request()
    {
        EditorApplication.delayCall -= Show;
        EditorApplication.delayCall += Show;
    }

    [MenuItem("Tools/KED/Refresh Title Preview")]
    private static void Show()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        Clear();
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        var bootstrap = Object.FindFirstObjectByType<ClassicBootstrap>(FindObjectsInactive.Include);
        var title = stage != null ? stage.prefabContentsRoot?.GetComponent<TitleScreen>() :
            Object.FindFirstObjectByType<TitleScreen>(FindObjectsInactive.Include);
        if (title == null) return;

        using var settings = bootstrap == null ? null : new SerializedObject(bootstrap);
        string project = settings == null ? "summer-project" : settings.FindProperty("projectFolder")?.stringValue?.Trim();
        if (string.IsNullOrEmpty(project)) return;
        string assets = Path.Combine(Application.dataPath, "..", project, "assets");
        string backgrounds = Path.Combine(assets, "backgrounds");
        if (Directory.Exists(backgrounds))
        {
            try
            {
                var index = new AssetIndex(Directory.EnumerateFiles(backgrounds)
                    .Where(f => Path.GetExtension(f).Equals(".png", System.StringComparison.OrdinalIgnoreCase))
                    .Select(f => (AssetKind.Background, "assets/backgrounds/" + Path.GetFileName(f))));
                var path = index.Resolve(AssetKey.Parse(AssetKind.Background, "cover"));
                if (path != null) _cover = Load(Path.Combine(assets, "..", path));
            }
            catch (System.FormatException e) { Debug.LogWarning(e.Message); }
        }
        _logo = Load(Path.Combine(assets, "title", "logo.png"));
        _main = Preview(title, "Cover", _cover);
        _extension = Preview(title, "Overhang", _cover);
        _brand = Preview(title, "Logo", _logo);
        SceneView.RepaintAll();
    }

    private static Image Preview(TitleScreen title, string name, Sprite sprite)
    {
        if (sprite == null) return null;
        var image = KedUIUtil.FindChild<Image>(title, name);
        if (image != null) image.overrideSprite = sprite;
        return image;
    }

    private static Sprite Load(string path)
    {
        if (!File.Exists(path)) return null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        Sprite sprite = null;
        try
        {
            if (!texture.LoadImage(File.ReadAllBytes(path), true)) return null;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
        catch (System.Exception error)
        {
            Debug.LogWarning("[Classic] 타이틀 견본을 읽지 못했습니다. " + error.Message);
            return null;
        }
        finally
        {
            if (sprite == null) Object.DestroyImmediate(texture);
        }
    }

    private static void Clear()
    {
        if (_main != null && _main.overrideSprite == _cover) _main.overrideSprite = null;
        if (_extension != null && _extension.overrideSprite == _cover) _extension.overrideSprite = null;
        if (_brand != null && _brand.overrideSprite == _logo) _brand.overrideSprite = null;
        _main = _extension = _brand = null;
        Release(_cover);
        Release(_logo);
        _cover = _logo = null;
    }

    private static void Release(Sprite sprite)
    {
        if (sprite == null) return;
        var texture = sprite.texture;
        Object.DestroyImmediate(sprite);
        Object.DestroyImmediate(texture);
    }
}
