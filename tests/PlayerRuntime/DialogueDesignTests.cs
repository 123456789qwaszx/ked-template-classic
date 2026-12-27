using System;
using System.IO;
using Ked.ProjectUI;
using Ked.Progression;
using Ked.Presentation.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public class DialogueDesignTests
{
    static string Fixture(string name) => Path.Combine(TestContext.CurrentContext.TestDirectory, "GE03", name);

    [Test]
    public void FilePathsPreserveRelativeNamesAndNormalizeWindowsRootsOnce()
    {
        const string relative = "assets/backgrounds/School/Room.PNG";
        Assert.AreEqual(relative, ProjectFilePath.ForIO(relative));
        if (!OperatingSystem.IsWindows())
        {
            Assert.AreEqual("/tmp/작품", ProjectFilePath.ForIO("/tmp/작품"));
            return;
        }
        Assert.AreEqual(@"\\?\C:\작품", ProjectFilePath.ForIO(@"C:\trial\..\작품"));
        const string unc = @"\\?\UNC\server\share\작품";
        Assert.AreEqual(unc, ProjectFilePath.ForIO(@"\\server\share\작품"));
        Assert.AreEqual(unc, ProjectFilePath.ForIO(unc));
    }

    [TestCase("inherit", null, null)]
    [TestCase("all", 76, 32)]
    [TestCase("reset-size", 76, null)]
    [TestCase("reject", 76, 32)]
    public void SharedExpectation(string name, int? bottom, int? size)
    {
        var input = DialogueDesign.Read(Fixture(name));
        var expected = JObject.Parse(File.ReadAllText(Path.Combine(Fixture(name), "design.json")));
        Assert.That(input.Bottom, Is.EqualTo(bottom));
        Assert.That(input.Size, Is.EqualTo(size));
        Assert.That(input.Image != null, Is.EqualTo(name == "all" || name == "reset-size"));
        Assert.That((string)input.Feedback(false)["state"], Is.EqualTo(name == "reject" ? "rejected" : "pending"));
        Assert.That(JToken.DeepEquals(expected, input.Feedback(true)), Is.True, input.Feedback(true).ToString());
    }

    [TestCase("\"bottom\":361", "bottom")]
    [TestCase("\"bottom\":-1", "bottom")]
    [TestCase("\"size\":true", "size")]
    [TestCase("\"size\":15", "size")]
    [TestCase("\"size\":27.0", "size")]
    [TestCase("\"size\":61", "size")]
    [TestCase("\"size\":32,\"size\":32", "dialogue")]
    [TestCase("\"size\":32,", "dialogue")]
    [TestCase("\"image\":\"../picture.png\"", "image")]
    [TestCase("\"image\":\"C:/picture.png\"", "image")]
    [TestCase("\"obsolete\":true", "dialogue")]
    public void RejectInvalidProperty(string body, string field)
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var ui = temp.CreateSubdirectory("game/ui");
            string file = Path.Combine(ui.FullName, "overrides.json");
            File.WriteAllText(file, "{\"formatVersion\":1,\"dialogue\":{" + body + "}}");
            var d = DialogueDesign.Read(temp.FullName);
            Assert.That(d.Property, Is.EqualTo(field));
            Assert.That((string)d.Feedback(true)["state"], Is.EqualTo("rejected"));
            File.Delete(file);
            var reset = DialogueDesign.Read(temp.FullName, d);
            Assert.That(reset.Valid && reset.Bottom == null && reset.Image == null && reset.Size == null);
            Assert.That(reset.Digest, Is.EqualTo("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"));
        }
        finally { temp.Delete(true); }
    }

    [Test]
    public void SameDigestCanRejectWithoutMutatingAcceptedImage()
    {
        var prior = DialogueDesign.Read(Fixture("all"));
        var invalid = DialogueDesign.Read(Fixture("reject"), prior);
        Assert.That(invalid.Digest, Is.EqualTo(prior.Digest));
        Assert.That(invalid.Property, Is.EqualTo("image"));
        Assert.That(prior.Valid && prior.Image != null && prior.Size == 32);
        Assert.That(DialogueDesign.Read(Fixture("all"), invalid).Valid);
    }

    [Test]
    public void ReportReevaluatesVisibilityUnlockAndYarnWithWorkingStats()
    {
        var scripts = new ScriptCatalog();
        string file = Path.Combine(TestContext.CurrentContext.TestDirectory, "game", "script",
            "dune_bazaar_01_camp_2.yarn");
        scripts.Book.Add(EpisodeScriptReader.Read(File.ReadAllText(file), "camp.yarn"));
        var opt = EpisodeOption.Choice("go", "b",
            new[] { ProgressionCondition.Stat("trust", ComparisonOp.Equal, 0) },
            new[] { ProgressionCondition.Stat("trust", ComparisonOp.GreaterOrEqual, 1) });
        var take = EpisodeOption.Choice("take", "b", statChanges: new[] { StatChange.Add("trust", 1) });
        var chapter = new ChapterDefinition("chapter", "test", "a",
            new[] { new StatDefinition("trust", "trust", StatType.Number, 0, 0, 2) },
            new[] { new EpisodeNode("a", "a", "dune_bazaar_01_camp_2_tip", new[] { opt, take }),
                    new EpisodeNode("b", "b", "end") });
        var state = ChapterState.CreateInitial(chapter.Stats, "a");
        var before = StudioConditions.Evaluate(chapter, state, scripts);
        var after = StudioConditions.Evaluate(chapter, state.ApplyChoice(chapter, take), scripts);
        Assert.That((bool)before["visible/trust/Equal/0"] && !(bool)after["visible/trust/Equal/0"]);
        foreach (string key in new[] { "unlock/trust/GreaterOrEqual/1", "yarn/dune_bazaar_01_camp_2_tip" })
            Assert.That(!(bool)before[key] && (bool)after[key]);
        Assert.That(state.GetStat("trust"), Is.Zero);
    }

    [Test]
    public void SceneMovementAndAckDoNotAdvanceLineOrEdit()
    {
        var scene = JObject.Parse(File.ReadAllText(Fixture("scene.json")));
        var design = DialogueDesign.Read(Fixture("all"));
        var display = new StudioDisplay("s", "p", Guid.NewGuid().ToString("N"), 123, true);
        display.Observe(new object(), "line:x", "play", true);
        var revision = display.Revision;
        display.Report(scene, design.Feedback(false));
        var first = (JObject)display.Snapshot();
        long count = display.ReportChange;
        display.Report(scene, design.Feedback(false));
        Assert.That(display.ReportChange, Is.EqualTo(count));
        scene["camera"]["x"] = 42;
        display.Report(scene, design.Feedback(true));
        Assert.That((long)first["scene"]["sequence"], Is.EqualTo(1));
        Assert.That((long)first["scene"]["camera"]["x"], Is.EqualTo(1));
        var update = (JObject)display.Snapshot();
        Assert.That((long)update["scene"]["sequence"], Is.EqualTo(2));
        Assert.That((string)update["design"]["state"], Is.EqualTo("displayed"));
        Assert.That(display.Revision, Is.EqualTo(revision));
        Assert.That(display.Edit, Is.Zero);
        display.Surface("home");
        display.Report(scene, design.Feedback(false));
        Assert.That(((JObject)display.Snapshot())["scene"], Is.Null);
    }

    [Test]
    public void OnlyV2HasLargerOutboundFrames()
    {
        var msg = new JObject { ["v"] = 2, ["scene"] = new string('a', 5200), ["design"] = "keep" };
        using var stream = new MemoryStream();
        Assert.Throws<IOException>(() => LivePreviewServer.Write(stream, msg));
        LivePreviewServer.WriteStudioReport(stream, msg);
        Assert.That(stream.Length, Is.GreaterThan(4098));
        stream.Position = 0;
        Assert.Throws<IOException>(() => LivePreviewServer.Read(stream));
        stream.SetLength(0);
        msg["scene"] = new string('a', 33000);
        LivePreviewServer.WriteStudioReport(stream, msg);
        stream.Position = 0;
        var ack = LivePreviewServer.Read(stream);
        Assert.That(ack["scene"], Is.Null);
        Assert.That((string)ack["design"], Is.EqualTo("keep"));
    }
}
