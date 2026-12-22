using System.IO;
using System.Linq;
using Ked.Presentation.Core;
using NUnit.Framework;

public class SampleProjectTests
{
    [Test]
    public void 견본_게임의_대본을_굽고_미리보기_줄과_앞_연출을_찾는다()
    {
        var game = Path.Combine(TestContext.CurrentContext.TestDirectory, "game");
        var files = Directory.GetFiles(game, "*.yarn", SearchOption.AllDirectories);
        Assert.That(files, Is.Not.Empty);
        var book = new ScriptBook();
        foreach (var file in files.OrderBy(path => path))
            book.Add(EpisodeScriptReader.Read(File.ReadAllText(file), file));
        book.CheckDetours();
        Assert.That(book.Problems, Is.Empty);
        foreach (var episode in book.Episodes)
        {
            Assert.That(episode.Refusals, Is.Empty, episode.Name);
            foreach (var line in episode.Lines)
            foreach (var at in line.Anchors.SelectMany(anchor => anchor.Commands))
            {
                var cmd = at.Command;
                Assert.That(cmd.Name, Is.Not.AnyOf("size", "size_reset"), line.Id);
                int depthIndex = cmd.Name switch { "depth" => 1, "slot" => 2, "bg_spawn" => 3, _ => -1 };
                if (depthIndex >= 0 && (cmd.Name == "depth" || cmd.Args.Count > depthIndex))
                    Assert.True(DepthLevelLabels.TryParseLevel(cmd.Arg(depthIndex), out _), line.Id);
            }
        }
        Assert.True(book.TryFindLine("line:db01_023", out _, out var target));
        Assert.That(target.Anchors.First().Name, Is.EqualTo("in"));
        Assert.That(target.Anchors.First().Commands, Is.Not.Empty);

        // Story Tools의 LivePreviewCheck는 이 줄의 처음·중간·끝을 대조한다.
        Assert.True(book.TryFindLine("line:db01_074", out _, out var movement));
        var start = movement.Anchors.Single(a => a.Name == "start").Commands.Select(at => at.Command);
        foreach (string direction in new[] { "left", "right" })
            Assert.That(start.Single(c => c.Name == direction).Arg(2), Is.EqualTo("0.8s"));
    }
}
