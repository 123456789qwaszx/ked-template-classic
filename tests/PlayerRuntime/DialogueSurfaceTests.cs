using System;
using System.IO;
using Ked.Samples.UI;
using NUnit.Framework;
using UnityEngine;

// 실제 파일 판독과 KedUIFlow의 적용·원복·회신을 실행한다. 그래픽 출력은 별도 Unity 검수에서 확인한다.
namespace UnityEngine
{
    public static class Application { public static bool isFocused => true; }
    public enum TextureFormat { RGBA32 }
    public enum SpriteMeshType { FullRect }
    public struct Vector2 { public Vector2(float x, float y) { } }
    public struct Rect { public Rect(int x, int y, int w, int h) { } }
    public class Texture2D : Object
    {
        public readonly int width, height;
        public Texture2D(int w, int h, TextureFormat format, bool mipmaps) { width = w; height = h; }
        public bool LoadImage(byte[] bytes, bool release) => bytes.Length > 0;
    }
    public class Sprite : Object
    {
        public Texture2D texture;
        public static Sprite Create(Texture2D image, Rect rect, Vector2 pivot, float ppu, uint extrude, SpriteMeshType mesh)
            => new() { texture = image };
    }
}

namespace TMPro { public class TMP_Text { } }

namespace Ked.Samples.UI
{
    public class PlayDialogueBox
    {
        public readonly TMPro.TMP_Text Line = new();
        public bool ProjectVisible = true, FailNext;
        public Sprite Sprite;
        public int? Bottom, Size;
        public void ApplyProjectDialogue(Sprite image, int? bottom, int? size)
        {
            Sprite = image;
            Bottom = bottom;
            if (FailNext) { FailNext = false; throw new InvalidOperationException(); }
            Size = size;
        }
    }

    public sealed partial class KedUIFlow
    {
        private readonly UIManager _ui = new();
        private bool IsPlayRoot => true;
        private object _dialog => null;
        private PlayScreen _playScreen => _ui.Screen;
        private sealed class TestLauncher { public bool IsTransitioning => false; }
        private readonly TestLauncher _launcher = new();
        internal PlayDialogueBox Box => _playScreen.Dialogue;
        internal void Rebuild()
        {
            _playScreen.Dialogue = new PlayDialogueBox();
            PollDialogue();
        }
    }
}

public class DialogueSurfaceTests
{
    static string Folder(string name) => Path.Combine(TestContext.CurrentContext.TestDirectory, "GE03", name);

    [Test]
    public void DisplayRequiresRenderedCurrentLineAndCurrentSurface()
    {
        var flow = new KedUIFlow();
        var line = new object();
        string State() => (string)flow.DialogueReport(line)["state"];
        flow.WatchDialogue(Folder("all"), false);
        Assert.That(State(), Is.EqualTo("pending"));
        flow.DialogueRendered(line, new TMPro.TMP_Text());
        Assert.That(State(), Is.EqualTo("pending"));
        flow.DialogueRendered(line, flow.Box.Line);
        Assert.That(State(), Is.EqualTo("displayed"));
        Assert.That((string)flow.DialogueReport(new object())["state"], Is.EqualTo("pending"));
        var old = flow.Box;
        flow.Rebuild();
        Assert.That(flow.Box.Sprite, Is.SameAs(old.Sprite));
        Assert.That(flow.Box.Bottom, Is.EqualTo(76));
        Assert.That(State(), Is.EqualTo("pending"));
        flow.DialogueRendered(line, old.Line);
        Assert.That(State(), Is.EqualTo("pending"));
        flow.DialogueRendered(line, flow.Box.Line);
        Assert.That(State(), Is.EqualTo("displayed"));
        flow.Box.ProjectVisible = false;
        Assert.That(State(), Is.EqualTo("pending"));
    }

    [Test]
    public void RejectedAndRepairedImagePreservePreviousSurfaceAndReuseItsTexture()
    {
        var flow = new KedUIFlow();
        void Apply(string name) => flow.WatchDialogue(Folder(name), false);
        Apply("all");
        var sprite = flow.Box.Sprite;
        Apply("reject");
        Assert.That((string)flow.DialogueReport(null)["state"], Is.EqualTo("rejected"));
        Assert.That(flow.Box.Sprite, Is.SameAs(sprite));
        Apply("all");
        Assert.That((string)flow.DialogueReport(null)["state"], Is.EqualTo("pending"));
        Apply("reset-size");
        Assert.That(flow.Box.Size, Is.Null);
        Assert.That(flow.Box.Bottom, Is.EqualTo(76));
        Assert.That(flow.Box.Sprite, Is.SameAs(sprite));
        Assert.That(sprite.Destroyed || sprite.texture.Destroyed, Is.False);
        Apply("inherit");
        Assert.That(flow.Box.Bottom, Is.Null);
        Assert.That(flow.Box.Sprite, Is.Null);
        Assert.That(sprite.Destroyed && sprite.texture.Destroyed, Is.True);
    }

    [Test]
    public void RealKitPngRecoversWithoutRewritingTheRejectedConfig()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var images = root.CreateSubdirectory("game/ui/images");
            var bytes = File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "dialogue-qa.png"));
            string key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
            var file = Path.Combine(images.FullName, key + ".png");
            var config = Path.Combine(root.FullName, "game/ui/overrides.json");
            void Save(int bottom, int size) => File.WriteAllText(config,
                Newtonsoft.Json.JsonConvert.SerializeObject(new { formatVersion = 1,
                    dialogue = new { image = $"game/ui/images/{key}.png", bottom, size } }));
            var flow = new KedUIFlow();
            void Read() => flow.WatchDialogue(root.FullName, false);
            File.WriteAllBytes(file, bytes);
            Save(104, 36);
            Read();
            var sprite = flow.Box.Sprite;
            Assert.That(sprite, Is.Not.Null);
            File.WriteAllBytes(file, bytes[..^12]);
            Save(64, 32);
            Read();
            var rejected = flow.DialogueReport(null);
            Assert.That((string)rejected["property"], Is.EqualTo("image"));
            Assert.That(flow.Box.Sprite, Is.SameAs(sprite));
            Assert.That(flow.Box.Bottom, Is.EqualTo(104));
            Assert.That(flow.Box.Size, Is.EqualTo(36));

            File.WriteAllBytes(file, bytes);
            Read();
            var line = new object();
            Assert.That((string)flow.DialogueReport(line)["state"], Is.EqualTo("pending"));
            flow.DialogueRendered(line, flow.Box.Line);
            var confirmed = flow.DialogueReport(line);
            Assert.That((string)confirmed["state"], Is.EqualTo("displayed"));
            Assert.That((string)confirmed["digest"], Is.EqualTo((string)rejected["digest"]));
            Assert.That(flow.Box.Sprite, Is.SameAs(sprite));
            Assert.That(flow.Box.Bottom, Is.EqualTo(64));
            Assert.That(flow.Box.Size, Is.EqualTo(32));
            File.Delete(config);
            Read();
            Assert.That(flow.Box.Sprite, Is.Null);
            Assert.That(flow.Box.Bottom, Is.Null);
            Assert.That(flow.Box.Size, Is.Null);
        }
        finally { root.Delete(true); }
    }

    [TestCase("inherit")]
    [TestCase("reset-size")]
    public void PartialBindingFailureRestoresImageAndBothNumbers(string target)
    {
        var flow = new KedUIFlow();
        flow.WatchDialogue(Folder("all"), false);
        var sprite = flow.Box.Sprite;
        flow.Box.FailNext = true;
        flow.WatchDialogue(Folder(target), false);
        var report = flow.DialogueReport(null);
        Assert.That((string)report["property"], Is.EqualTo("dialogue"));
        Assert.That((string)report["state"], Is.EqualTo("rejected"));
        Assert.That(flow.Box.Sprite, Is.SameAs(sprite));
        Assert.That(flow.Box.Bottom, Is.EqualTo(76));
        Assert.That(flow.Box.Size, Is.EqualTo(32));
        Assert.That(sprite.Destroyed, Is.False);
    }
}
