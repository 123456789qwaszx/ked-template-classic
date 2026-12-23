using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using Ked.Progression.Save;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ked.Samples.UI
{
    public sealed partial class ClassicLibrary
    {
        private const int MaxWidth = 320, MaxHeight = 180;
        private string _artFolder => Path.Combine(Path.GetDirectoryName(_file), "classic", "thumbs");
        private readonly List<(string key, Sprite sprite)> _art = new();
        public Func<PresentationStage> SlotStage { private get; set; }

        // 원본은 무대에서 빌린다. 카메라 화면이나 직전에 해금한 그림을 대신 쓰지 않는다.
        public Sprite CurrentSlotArt()
        {
            var stage = SlotStage?.Invoke();
            if (stage == null) return null;
            var rigs = new List<CharacterRigRefs>();
            stage.characterRigs.CollectAliveRigs(rigs);
            Sprite result = null;
            int front = -1;
            foreach (var rig in rigs)
            {
                if (!rig.IsBackground || rig.Space?.Key != StageRoles.MainStageKey) continue;
                var image = rig.CharacterPortraitSprite_Image;
                if (!image || !image.isActiveAndEnabled || !image.overrideSprite ||
                    image.color.a <= 0 || image.canvasRenderer.GetInheritedAlpha() <= 0) continue;
                int order = rig.RigRoot.GetSiblingIndex();
                if (order <= front) continue;
                front = order;
                result = image.overrideSprite;
            }
            return result;
        }

        // 캡처하지 못한 저장은 그림 없이 둔다. 본문을 다시 쓸 때마다 새 키가 생긴다.
        public void SaveSlotArt(string dataKey)
        {
            if (!ValidKey(dataKey)) return;
            try
            {
                var source = CurrentSlotArt();
                if (source) WriteArt(dataKey, CaptureArt(source));
            }
            catch (Exception e) when (ArtError(e)) { Debug.LogWarning("[저장 그림] " + e.Message); }
        }

        public void CopySlotArt(string oldDataKey, string newDataKey)
        {
            if (!ValidKey(oldDataKey) || !ValidKey(newDataKey) || oldDataKey == newDataKey) return;
            try { WriteArt(newDataKey, ReadArt(oldDataKey)); }
            catch (Exception e) when (ArtError(e)) { Debug.LogWarning("[저장 그림] " + e.Message); }
        }

        public void DeleteSlotArt(string dataKey)
        {
            if (!ValidKey(dataKey)) return;
            DropArt(_art.FindIndex(item => item.key == dataKey));
            try
            {
                string path = ArtPath(dataKey);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e) when (ArtError(e)) { Debug.LogWarning("[저장 그림] " + e.Message); }
        }

        public Sprite SlotArt(string dataKey)
        {
            if (!ValidKey(dataKey)) return null;
            int index = _art.FindIndex(item => item.key == dataKey);
            if (index >= 0)
            {
                var hit = _art[index];
                _art.RemoveAt(index);
                if (hit.sprite)
                {
                    _art.Add(hit);
                    return hit.sprite;
                }
            }

            Texture2D texture = null;
            try
            {
                byte[] png = ReadArt(dataKey);
                if (png == null) return null;
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(png, markNonReadable: true)) return null;
                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                if (!sprite) return null;
                texture = null; // 이후부터는 목록이 소유한다.
                if (_art.Count >= 32) DropArt(0);
                _art.Add((dataKey, sprite));
                return sprite;
            }
            catch (Exception e) when (ArtError(e)) { return null; }
            finally { ReleaseArtObject(texture); }
        }

        public void ReleaseSlotArt()
        {
            while (_art.Count != 0) DropArt(_art.Count - 1);
        }

        private void DropArt(int index)
        {
            if (index < 0) return;
            var sprite = _art[index].sprite;
            _art.RemoveAt(index);
            if (!sprite) return;
            ReleaseArtObject(sprite.texture);
            ReleaseArtObject(sprite);
        }

        private static void ReleaseArtObject(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        private static bool ValidKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.StartsWith("quick-", StringComparison.Ordinal)) key = key.Substring(6);
            return key.Length == 32 && Guid.TryParseExact(key, "N", out _);
        }

        private static bool ArtError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is ArgumentException || e is InvalidOperationException || e is UnityException || e is JsonException ||
            e is NotSupportedException || e is FormatException || e is System.Security.SecurityException;

        private sealed class Thumbnail
        {
            public string Scope;
            public string Key;
            public byte[] Png;
        }

        private string ArtPath(string key) => Path.Combine(_artFolder, key + ".json");

        private void WriteArt(string key, byte[] png)
        {
            if (png == null) return;
            var item = new Thumbnail { Scope = Scope, Key = key, Png = png };
            AtomicFile.WriteAllText(ArtPath(key), JsonConvert.SerializeObject(item));
            DropArt(_art.FindIndex(cached => cached.key == key));
        }

        private byte[] ReadArt(string key)
        {
            var file = new FileInfo(ArtPath(key));
            if (!file.Exists || file.Length > 384 * 1024) return null;
            var item = JsonConvert.DeserializeObject<Thumbnail>(File.ReadAllText(file.FullName));
            if (item == null || item.Scope != Scope || item.Key != key) return null;
            // 손상된 파일에서 거대한 텍스처를 할당하지 않도록 PNG 크기를 먼저 제한한다.
            byte[] png = item.Png;
            if (png == null || png.Length < 33 || png[0] != 137 || png[1] != 80 ||
                png[2] != 78 || png[3] != 71 || png[16] != 0 || png[17] != 0 ||
                png[20] != 0 || png[21] != 0) return null;
            int width = png[18] * 256 + png[19], height = png[22] * 256 + png[23];
            return width > 0 && width <= MaxWidth && height > 0 && height <= MaxHeight ? png : null;
        }

        // 프로젝트 그림은 CPU에서 읽을 수 없는 텍스처다. 배경 부분만 작은 버퍼로 옮긴다.
        private static byte[] CaptureArt(Sprite source)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
                (source.packed && source.packingRotation != SpritePackingRotation.None)) return null;
            var texture = source.texture;
            Rect area = source.textureRect;
            if (!texture || area.width <= 0 || area.height <= 0) return null;
            float scale = Mathf.Min(MaxWidth / area.width, MaxHeight / area.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(area.width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(area.height * scale));
            var previous = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            Texture2D small = null;
            try
            {
                Graphics.Blit(texture, buffer, new Vector2(area.width / texture.width, area.height / texture.height),
                    new Vector2(area.x / texture.width, area.y / texture.height));
                RenderTexture.active = buffer;
                small = new Texture2D(w, h, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                return small.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(buffer);
                ReleaseArtObject(small);
            }
        }
    }
}
