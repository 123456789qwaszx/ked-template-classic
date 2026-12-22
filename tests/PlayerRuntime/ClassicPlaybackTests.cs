using System;
using System.IO;
using Ked.Presentation.Core;
using Ked.Samples.UI;
using NUnit.Framework;
using UnityEngine;

// 파일 I/O와 읽음·음량 계산은 실제 코드를 사용하고, Unity 해시와 오디오 출력은 대역으로 둔다.
namespace UnityEngine
{
    public static class Hash128 { public static string Compute(string text) => text; }
}
namespace Ked.Progression.Save { public sealed class LocalFileSaveStore { } }
public sealed class ScriptCatalog
{
    public readonly ScriptBook Book = new();
    public bool TryGetEpisode(string name, out EpisodeScript episode) => Book.TryGetEpisode(name, out episode);
}

public sealed class ClassicPlaybackTests
{
    [Test]
    public void OnlyOrdinaryVisibleAuthoredLinesAreReadAcrossRestarts()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        ClassicLibrary Open() => new ClassicLibrary(root, null, null, "3", "test", true);
        var line = new EpisodeLine { HasAuthoredId = true, Id = "line:db01_b01", Text = "귀띔" };
        try
        {
            var history = Open();
            history.Enter(line, false);
            history.Shown(false);
            history.Enter(line, true);
            Assert.IsFalse(history.WasRead);
            history.Shown(true);
            history.Enter(line, true);
            Assert.IsFalse(history.WasRead);
            history.Shown(false);
            history.Finish("route-a");
            history = Open();
            history.Enter(line, true);
            Assert.IsTrue(history.WasRead && history.Ended("route-a"));
            line.Text = "바뀐 귀띔";
            history.Enter(line, true);
            Assert.IsFalse(history.WasRead);
            File.WriteAllText(Path.Combine(root, "reading.json"), "{broken");
            Open().Finish("route-b");
            Assert.IsTrue(Open().Ended("route-b"));
            Assert.AreEqual("{broken", File.ReadAllText(Path.Combine(root, "reading.json")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Test]
    public void RapidSkipStopsAndCannotRestartOnUnreadLine()
    {
        var runtime = new PresentationRuntime();
        bool read = true;
        runtime.Features.AllowRapidSkip = () => read;
        runtime.Features.BeginRapidSkip();
        Assert.IsTrue(runtime.State.IsRapidSkipMode);
        read = false;
        runtime.Features.Tick();
        Assert.IsFalse(runtime.State.IsRapidSkipMode);
        runtime.Features.BeginRapidSkip();
        Assert.IsFalse(runtime.State.IsRapidSkipMode);
    }

    [Test]
    public void SpeakerGainsAreIndependentAndReplayUsesOriginalLine()
    {
        var line = new EpisodeLine { Speaker = "화자", Tags = new[] { "speaker-id=maru" } };
        Assert.AreEqual("maru", ClassicLibrary.Speaker(line));
        var source = new AudioSource { volume = .8f };
        var player = new VoicePlayer(source, null, new PlaybackClock());
        player.SpeakerGain = id => id == "maru" ? 0 : .5f;
        player.SpeakerId = "maru";
        player.Play(new AudioClip());
        Assert.AreEqual(0, source.volume);
        player.SpeakerId = "dain";
        player.Play(new AudioClip());
        Assert.AreEqual(.4f, source.volume);
        player.SpeakerGain = _ => 1;
        player.RefreshVolume();
        Assert.AreEqual(.8f, source.volume);
        var runtime = new PresentationRuntime();
        runtime.Features.BeforeReplayVoice = id => player.SpeakerId = id;
        runtime.Record("maru", "v1");
        Assert.IsTrue(runtime.Features.ReplayVoice(runtime.Features.Backlogs[0]));
        Assert.AreEqual("maru", player.SpeakerId);
    }
}
