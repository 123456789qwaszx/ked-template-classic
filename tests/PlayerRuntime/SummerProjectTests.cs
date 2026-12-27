using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ked.AssetKeys;
using Ked.Presentation.Core;
using Ked.Progression;
using Ked.ProjectUI;
using Newtonsoft.Json;
using NUnit.Framework;

public class SummerProjectTests
{
    private const string ChapterId = "summer_frequency_01";
    private const string Booth = ChapterId + "_booth";
    private static string Project => Path.Combine(TestContext.CurrentContext.TestDirectory, "summer-project");
    private readonly ScriptBook _book = new();
    private IEnumerable<EpisodeLine> Lines => _book.Episodes.SelectMany(e => e.Lines);
    private ChapterDefinition _chapter;

    [OneTimeSetUp]
    public void 배포된_방송실_대본과_진행표를_읽는다()
    {
        var json = File.ReadAllText(Path.Combine(Project, ChapterId + ".progression.json"));
        var result = ProgressionLoader.Load(JsonConvert.DeserializeObject<ChapterProgressionDto>(json));
        Assert.That(result.IsValid && !result.HasErrors, Is.True, string.Join("\n", result.Diagnostics));
        _chapter = result.Chapter;

        var file = Path.Combine(Project, Booth + ".yarn");
        var warnings = new List<string>();
        _book.Add(EpisodeScriptReader.Read(File.ReadAllText(file), file, warnings));
        _book.CheckDetours();
        Assert.That(warnings, Is.Empty);
        Assert.That(_book.Problems, Is.Empty);
    }

    [Test]
    public void 한_장면의_네_에피소드에_재생할_대본과_저장할_줄_ID가_있다()
    {
        Assert.That(_chapter.ChapterId, Is.EqualTo(ChapterId));
        Assert.That(Lines.Select(line => line.Id),
            Is.EquivalentTo(Enumerable.Range(1, 17).Select(i => $"line:sf01_{i:000}")));
        Assert.That(_chapter.Nodes, Has.Count.EqualTo(4));
        Assert.That(_chapter.Nodes.Select(n => n.SceneId).Distinct(), Has.Exactly(1).Items);
        Assert.That(_chapter.Nodes.Select(n => n.DialogueEntryId),
            Is.EquivalentTo(_book.Episodes.Select(e => e.Name)));
        foreach (var node in _chapter.Nodes)
        {
            Assert.That(node.DialogueEntryId, Is.EqualTo(node.EpisodeId));
            Assert.True(_book.TryGetEpisode(node.DialogueEntryId, out var episode), node.EpisodeId);
            Assert.That(episode.Refusals, Is.Empty, episode.Name);
            Assert.That(episode.Lines, Is.Not.Empty, episode.Name);
            Assert.That(episode.UntaggedLineCount, Is.Zero, episode.Name);
        }
    }

    [TestCase(Booth + "_02")]
    [TestCase(Booth + "_03")]
    public void 각_선택에서_마지막_에피소드로_자동_합류해_끝난다(string branchId)
    {
        var entry = _chapter.CreateEntryState();
        Assert.That(entry.CurrentEpisodeId, Is.EqualTo(Booth + "_01"));
        var choices = ChapterTransition.Resolve(_chapter, entry);
        Assert.That(choices.Kind, Is.EqualTo(ChapterAdvanceKind.AwaitPlayerChoice));
        Assert.That(choices.Options, Has.Count.EqualTo(2));
        var choice = choices.Options.Single(o => o.Option.TargetEpisodeId == branchId);
        Assert.True(choice.IsSelectable);
        Assert.That(choice.Option.ChoiceLabel, Is.Not.Null.And.Not.Empty);

        var branch = entry.ApplyChoice(_chapter, choice.Option);
        var next = ChapterTransition.Resolve(_chapter, branch);
        Assert.That(next.Kind, Is.EqualTo(ChapterAdvanceKind.AutoAdvance));
        var ending = branch.ApplyChoice(_chapter, next.Options.Single().Option);
        Assert.That(ending.CurrentEpisodeId, Is.EqualTo(Booth + "_04"));
        Assert.That(ChapterTransition.Resolve(_chapter, ending).Kind, Is.EqualTo(ChapterAdvanceKind.ChapterEnded));
    }

    [Test]
    public void 방송실_도입의_세_줄을_쌓고_일반_대사로_돌아온다()
    {
        Assert.True(_book.TryGetEpisode(_chapter.StartNode.DialogueEntryId, out var opening));
        Assert.That(opening.Lines.Count, Is.GreaterThanOrEqualTo(5));
        for (int i = 0; i < 5; i++)
            Assert.That(opening.Lines[i].Id, Is.EqualTo($"line:sf01_{i + 1:000}"));

        foreach (var line in Lines)
        {
            bool hasKind = DialogueBoxTagResolver.TryResolveBoxKind(line.Tags?.ToArray(), out var kind);
            bool stack = line.Id is "line:sf01_002" or "line:sf01_003" or "line:sf01_004";
            var expected = stack ? DialogueBoxKind.Stack : DialogueBoxKind.Surface;
            Assert.That(hasKind ? kind : DialogueBoxKind.Surface, Is.EqualTo(expected), line.Id);
        }
    }

    private IEnumerable<StageCommand> CommandsAt(int number, string anchor = "in")
    {
        var id = $"line:sf01_{number:000}";
        Assert.True(_book.TryFindLine(id, out _, out var line), id);
        return line.Anchors.Single(a => a.Name == anchor).Commands.Select(at => at.Command);
    }

    [Test]
    public void 두_라디오_대사는_글이_보이기_전에_같은_확대_구도를_잡는다()
    {
        var tuning = new StageReducerTuning
        {
            ReferenceStageWidth = UnitToken.DefaultReferenceStageWidth,
            BaseResolution = new Vec2(1920, 1080)
        };
        ShotIntentState ShotAt(int number)
        {
            var commands = CommandsAt(number).Where(c => c.Name.StartsWith("shot_", StringComparison.Ordinal));
            var state = StageReducer.ApplyAll(StageReducer.CreateInitialState(tuning), commands, tuning);
            Assert.That(state.Unhandled, Is.Empty);
            return state.Shot;
        }

        var first = ShotAt(4);
        Assert.That(first.Zoom, Is.Positive);
        Assert.That(first.PanInRigSpace, Is.Not.EqualTo(Vec2.Zero));
        Assert.That(ShotAt(13), Is.EqualTo(first));
    }

    [Test]
    public void 첫_화면의_배경과_음악을_열고_두_경로의_효과음을_읽는다()
    {
        var opening = CommandsAt(1).ToList();
        var spawn = opening.Single(c => c.Name == "bg_spawn");
        Assert.True(opening.Skip(opening.IndexOf(spawn) + 1).Any(c =>
            c.Name == "bg_fade_in" && c.Arg(0) == spawn.Arg(0)));
        Assert.True(opening.Any(c => c.Name == "bgm"));
        var smile = CommandsAt(17).Single(c => c.Name == "bg_sprite");
        Assert.That(smile.Arg(0), Is.EqualTo(spawn.Arg(0)));
        Assert.That(smile.Arg(1), Is.Not.EqualTo(spawn.Arg(1)));
        Assert.True(CommandsAt(17, "end").Any(c => c.Name == "stop_bgm"));
        var tuningSound = CommandsAt(3).Single(c => c.Name == "sfx").Arg(0);
        Assert.That(CommandsAt(10).Single(c => c.Name == "sfx").Arg(0), Is.EqualTo(tuningSound));
        Assert.True(CommandsAt(15, "end").Any(c => c.Name == "sfx"));

        var assets = Path.Combine(Project, "assets");
        var index = new AssetIndex(Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories)
            .Select(path => (Path.GetExtension(path).Equals(".wav", StringComparison.OrdinalIgnoreCase)
                ? AssetKind.Audio : AssetKind.Background, Path.GetRelativePath(Project, path).Replace('\\', '/'))));
        foreach (var at in Lines.SelectMany(l => l.Anchors).SelectMany(a => a.Commands))
        {
            var cmd = at.Command;
            var key = cmd.Name switch
            {
                "bg_spawn" or "bg_sprite" => AssetKey.Parse(AssetKind.Background, cmd.Arg(1)),
                "bgm" or "sfx" or "voice" => AssetKey.Parse(AssetKind.Audio, cmd.Arg(0)),
                _ => null
            };
            if (key == null) continue;
            var path = index.Resolve(key);
            Assert.NotNull(path, cmd.ToString());
            var bytes = File.ReadAllBytes(Path.Combine(Project, path));
            if (key.Kind == AssetKind.Background)
                DialoguePng.Validate(bytes);
            else
            {
                Assert.True(WavReader.TryRead(bytes, out var wav, out var error), $"{key} {error}");
                Assert.That(wav.Frames, Is.Positive, key.Value);
            }
        }
    }
}
