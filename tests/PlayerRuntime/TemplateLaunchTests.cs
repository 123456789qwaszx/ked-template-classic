using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public sealed class TemplateLaunchTests
{
    private const string Game = "ked-template-classic";
    private const string Project = "11111111111111111111111111111111";
    private static readonly string[] Features = { "studioHome", "distributionHome", "previewLine",
        "previewStart", "seek", "stand", "display", "replaceText" };
    private static string Fixtures => Path.Combine(TestContext.CurrentContext.TestDirectory, "L08");
    private string _root;
    private string Script => Path.Combine(_root, "game", "script");

    internal static void Prepare(string root, bool common)
    {
        string source = Path.Combine(common ? Fixtures : TestContext.CurrentContext.TestDirectory, "game", "script");
        if (!Directory.Exists(source) && common) Assert.Ignore("ked-launcher/docs/L08 필요");
        string folder = Directory.CreateDirectory(Path.Combine(root, "game", "script")).FullName;
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
        Manifest(root, false);
    }

    private static void Manifest(string root, bool distribution)
    {
        var info = JObject.FromObject(new {
            format = "ked-project/2", projectId = Project, name = "야간 열차",
            template = new { id = Game, version = "0.7.2", fingerprint = new string('b',64),
                contentVersion = 1, saveVersion = 1 }
        });
        if (distribution) info["distribution"] = true;
        File.WriteAllText(Path.Combine(root, "ked-project.json"), info.ToString());
    }

    internal static TemplateLaunch Resolve(string root, string mode, params string[] extra) =>
        TemplateLaunch.Resolve(new[] { "--project", root, "--ked-launch", mode }.Concat(extra).ToArray(),
            Game, "0.7.2", Features);

    [SetUp]
    public void Setup()
    {
        _root = Directory.CreateTempSubdirectory("Classic 작품 ").FullName;
        Prepare(_root, true);
    }

    [TearDown]
    public void Cleanup() => Directory.Delete(_root, true);

    [Test]
    public void CommonCliAndDisplay()
    {
        foreach (var item in JArray.Parse(File.ReadAllText(Path.Combine(Fixtures, "cli.json"))))
        {
            Manifest(_root, (bool)item["distribution"]);
            var args = item["argv"].Values<string>().Select(x => x == @"D:\KED\야간 열차" ? _root : x).ToArray();
            TestDelegate call = () => TemplateLaunch.Resolve(args, Game, "0.7.2", Features);
            if ((bool)item["accept"]) Assert.DoesNotThrow(call, item.ToString());
            else Assert.Throws<InvalidDataException>(call, item.ToString());
        }
        var data = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures, "display.json")));
        foreach (var item in data["cases"])
        {
            bool consumed = (bool)item["consumed"];
            Assert.AreEqual((bool)item["accept"],
                StudioDisplay.TryConsume((JObject)data["pending"], (JObject)item["reply"], ref consumed));
            Assert.False(StudioDisplay.TryConsume((JObject)data["pending"], (JObject)item["reply"], ref consumed));
        }
    }

    [Test]
    public void IndexedStartAndSecondChapter()
    {
        var start = Resolve(_root, "previewStart");
        Assert.AreEqual("z_depart", start.Script.StartChapterId);
        CollectionAssert.AreEqual(new[] { "z_depart", "a_arrive" }, start.Script.Chapters);
        Assert.True(start.Script.HasLine("line:demo_001"));
        Assert.IsNull(start.SaveRoot("user"));
        var seek = Resolve(_root, "seek", "--preview-line", "line:demo_002", "--at-us", "600000");
        Assert.AreEqual(600000L, seek.AtUs);
        Assert.IsNull(seek.SaveRoot("user"));
        var request = JObject.FromObject(new { studioRequest = Guid.NewGuid().ToString("N"),
            kedLaunch = "previewLine", previewLine = "line:demo_002" });
        Assert.True(PlayerRequestFile.TryRead(request.ToString(), out var next, out _));
        Assert.True(start.Accept(next));
        Assert.False(start.Accept(next));
        Manifest(_root, true);
        next.StudioRequest = Guid.NewGuid().ToString("N");
        Assert.False(start.Accept(next));
    }

    [Test]
    public void SeparateHomes()
    {
        var home = Resolve(_root, "studioHome");
        Assert.AreEqual(Path.Combine("user","saves","studio",Project,Game,"1"), home.SaveRoot("user"));
        Manifest(_root, true);
        var release = Resolve(_root, "distributionHome");
        Assert.AreEqual(Path.Combine("user","saves","release",Project,Game,"1"), release.SaveRoot("user"));
        Assert.IsNull(release.StudioFolder);
        Assert.IsNull(LivePreviewServer.Open(release));
        Assert.IsNull(StudioConnection.Open(release));
    }

    [TestCase("missing")]
    [TestCase("duplicate")]
    [TestCase("parent")]
    public void RejectDamagedScript(string cause)
    {
        var path = Directory.GetFiles(Script, "a*.yarn").Single();
        if (cause == "missing") File.Delete(path);
        if (cause == "duplicate") File.WriteAllText(path, File.ReadAllText(path).Replace("demo_002", "demo_001"));
        if (cause == "parent")
        {
            path = Path.Combine(Script, "index.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("a_arrive.", "../a_arrive."));
        }
        Assert.Throws<InvalidDataException>(() => Resolve(_root, "studioHome"));
    }
}
