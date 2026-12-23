using System.IO;
using Ked.Samples.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 프리팹 파일에는 작품 경로나 임시 Sprite를 저장하지 않는다.
[InitializeOnLoad]
internal static class ClassicTitlePreview
{
    private static Sprite _cover;
    private static Image _image;

    static ClassicTitlePreview()
    {
        PrefabStage.prefabStageOpened += Show;
        PrefabStage.prefabStageClosing += _ => Clear();
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.delayCall += () => Show(PrefabStageUtility.GetCurrentPrefabStage());
    }

    private static void Show(PrefabStage stage)
    {
        Clear();
        if (stage == null || EditorApplication.isPlayingOrWillChangePlaymode || stage.prefabContentsRoot == null ||
            !stage.prefabContentsRoot.TryGetComponent<TitleScreen>(out var title)) return;

        _image = KedUIUtil.FindChild<Image>(title, "PreviewScene");
        if (_image == null || _image.sprite != null) return;
        var bootstrap = Object.FindFirstObjectByType<ClassicBootstrap>(FindObjectsInactive.Include);
        using var settings = bootstrap == null ? null : new SerializedObject(bootstrap);
        var project = settings == null ? "summer-project" : settings.FindProperty("projectFolder")?.stringValue?.Trim();
        if (string.IsNullOrEmpty(project)) return;
        var folder = Path.Combine(Application.dataPath, "..", project, "assets", "backgrounds");
        var path = Path.Combine(folder, "cover.png");
        if (!File.Exists(path)) path = Path.Combine(folder, "bazaar_street_day.png");
        if (!File.Exists(path)) return;

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            if (!texture.LoadImage(File.ReadAllBytes(path), true)) return;
            _cover = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            _cover.hideFlags = HideFlags.HideAndDontSave;
            _image.overrideSprite = _cover;
        }
        catch (System.Exception error)
        {
            Debug.LogWarning("[Classic] 타이틀 견본을 읽지 못했습니다. " + error.Message);
        }
        finally
        {
            if (_cover == null) Object.DestroyImmediate(texture);
        }
    }

    private static void Clear()
    {
        if (_image != null && _image.overrideSprite == _cover) _image.overrideSprite = null;
        _image = null;
        if (_cover == null) return;
        var texture = _cover.texture;
        Object.DestroyImmediate(_cover);
        Object.DestroyImmediate(texture);
        _cover = null;
    }
}
