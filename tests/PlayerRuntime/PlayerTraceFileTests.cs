using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Ked.Presentation.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public sealed class PlayerTraceFileTests
{
    private sealed class Spec : CommandSpecBase
    {
    }

    private sealed class Command : ISequenceCommand
    {
        public bool WaitForCompletion { get; set; }
        public IEnumerator Execute(CommandRunScope scope)
        {
            if (WaitForCompletion && !scope.ShouldCompressCommandExecution)
                yield return null;
        }
    }

    private sealed class Factory : INodeCommandFactory, ICommandCompressionPolicy
    {
        public bool ShouldCompress { get; set; }
        public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
        {
            command = new Command { WaitForCompletion = spec.wait };
            return true;
        }
    }

    private PlaybackClock _clock;
    private CommandExecutor _executor;
    private CommandPlaybackDriver _driver;
    private Factory _factory;
    private List<LinePlaybackTrace.Report> _results;

    [SetUp]
    public void SetUp()
    {
        _results = new();
        _clock = new PlaybackClock();
        _clock.AdvanceFrame(10, 10);
        _executor = new CommandExecutor();
        _factory = new Factory();
        _executor.Initialize(new CompositeCommandFactory(_factory));
        var session = new PresentationScopeSession(_executor, _factory);
        session.Start();
        _driver = new CommandPlaybackDriver(_executor, session);
        _driver.BeginUnit();
    }

    private LinePlaybackTrace Begin() => new(_clock, "line:x", 2, _results.Add);

    private static LineAnchor Anchor(string name, LineAnchorKind kind)
    {
        var anchor = new LineAnchor(name, kind, 0);
        anchor.Commands.Add(new AtCommand(name, new StageCommand("pause", new[] { "0.25s" })));
        return anchor;
    }

    [Test]
    public void 압축과_서두르기를_남기고_같은_파일에_완료한_줄만_교체한다()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var trace = Begin();
            var batch = trace.Open(Anchor("start", LineAnchorKind.Start));
            batch.Bind("pause", 0, 1);
            _factory.ShouldCompress = true;
            _driver.PlayInStep(new Spec[] { new() { wait = true } }, batch);
            trace.Displayed(default, new CancellationToken(true));
            var first = _results.Single();
            PlayerTraceFile.Write(folder, first);
            string path = Path.Combine(folder, PlayerTraceFile.Name);
            var json = JObject.Parse(File.ReadAllText(path));
            Assert.True((bool)json["hurried"]);
            Assert.True((bool)json["events"][1]["compressed"]);
            Assert.That((long)json["events"][1]["atUs"], Is.Zero);
            Assert.That((string)json["lineId"], Is.EqualTo("line:x"));
            Assert.That((int)json["version"], Is.EqualTo(1));

            var again = Begin();
            again.Open(new LineAnchor("start", LineAnchorKind.Start, 0));
            again.Displayed(default, default);
            PlayerTraceFile.Write(folder, _results.Last());
            var latest = JObject.Parse(File.ReadAllText(path));
            Assert.That((string)latest["traceId"], Is.Not.EqualTo(first.traceId));
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(1));
        }
        finally { Directory.Delete(folder, true); }
    }

}
