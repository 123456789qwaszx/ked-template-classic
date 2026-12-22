using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public sealed class TemplateLaunchTests
{
    private const string Game = "ked-template-cycle";
    private const string Project = "11111111111111111111111111111111";
    private const string Target = "22222222222222222222222222222222";
    private string _folder;
    private string Selection => Path.Combine(_folder, "ked-player.json");
    private string[] Args(string intent) => new[] { "--project",_folder,"--ked-launch",intent,
        "--project-id",Project,"--target-id",Target,"--template-id",Game,"--template-version","1.0.0",
        "--target-story","cycle","--content-version","1","--save-version","1" };

    [SetUp]
    public void Setup()
    {
        _folder = Directory.CreateTempSubdirectory("ked-작품 ").FullName;
        Directory.CreateDirectory(Path.Combine(_folder,"game","story","cycle"));
        File.WriteAllText(Path.Combine(_folder,"ked-project.json"),"{\"format\":\"ked-project/1\",\"player\":\"0.6\"}");
        File.WriteAllText(Selection, JObject.FromObject(new {
            format=TemplateLaunch.Selection, projectId=Project, targetId=Target, templateId=Game,
            version="1.0.0",fingerprint=new string('b',64),contentVersion=1,saveVersion=1,story="cycle"
        }).ToString());
    }

    [TearDown]
    public void Cleanup() => Directory.Delete(_folder, true);

    [Test]
    public void HomeIsNotNewGameAndDistributionHasSameSaves()
    {
        var args=Args("studioHome");
        var studio=TemplateLaunch.Resolve(args,_folder,Game,"1.0.0");
        Assert.That(studio.Home && studio.AcceptStart(args));
        Assert.That(studio.AcceptStart(args.Concat(new[]{"--story","cycle"}).ToArray()), Is.False);
        Assert.That(studio.SaveRoot("user"), Is.EqualTo(Path.Combine("user","saves",Game,Project,Target)));
        Assert.Throws<InvalidDataException>(()=>TemplateLaunch.Resolve(Array.Empty<string>(),_folder,Game,"1.0.0"));
        File.Delete(Selection);
        var player=TemplateLaunch.Resolve(Args("distributionHome"),_folder,Game,"1.0.0");
        Assert.That(player.Home && player.Distribution && !player.First(Target));
        Assert.That(player.SaveRoot("user"),Is.EqualTo(studio.SaveRoot("user")));
        File.WriteAllText(Path.Combine(_folder,"ked-template.required"),TemplateLaunch.Selection);
        Assert.Throws<InvalidDataException>(()=>TemplateLaunch.Resolve(Array.Empty<string>(),_folder,Game,"1.0.0"));
    }

    [Test]
    public void StandaloneSampleIsWritableWithoutModifyingPackageOrOverwritingEdits()
    {
        var source=Directory.CreateDirectory(Path.Combine(_folder,"sample-project")).FullName;
        var player=Directory.CreateDirectory(Path.Combine(_folder,"Player")).FullName;
        var user=Path.Combine(_folder,"user");
        File.WriteAllText(Path.Combine(source,"script"),"original");
        string Copy() => TemplateLaunch.SampleCopy(player,user,Game,"1.0.0");
        File.WriteAllText(Path.Combine(Copy(),"script"),"edit");
        Assert.That(File.ReadAllText(Path.Combine(Copy(),"script")), Is.EqualTo("edit"));
        Assert.That(File.ReadAllText(Path.Combine(source,"script")), Is.EqualTo("original"));
    }

    [TestCase("--save-version","2")]
    [TestCase("--template-id","ked-template-classic")]
    [TestCase("--content-version","01")]
    [TestCase("--target-id",Project)]
    [TestCase("--target-story","../cycle")]
    [TestCase("--project-id","../project")]
    public void MismatchedBindingsStopBeforePlayback(string option,string value)
    {
        var args=Args("studioHome");
        args[Array.IndexOf(args,option)+1]=value;
        Assert.Throws<InvalidDataException>(()=>TemplateLaunch.Resolve(args,_folder,Game,"1.0.0"));
    }

    [Test]
    public void ReplayedAndUnsupportedRequestsCannotStartAStory()
    {
        var args=Args("seek").Concat(new[]{"--preview-line","line:item","--at-us","0"}).ToArray();
        var launch=TemplateLaunch.Resolve(args,_folder,Game,"1.0.0");
        Assert.That(launch.AcceptStart(args) && !launch.Home);
        Assert.That(!launch.AcceptStart(Args("seek")));
        Assert.That(launch.First(Target) && !launch.First(Target) && !launch.First(null));
        Assert.That(!launch.Accept(new PlayerRequestFile { KedLaunch="story", Story="cycle" }));
        Assert.That(!launch.Accept(new PlayerRequestFile { KedLaunch="previewLine", Line="line:item" }));
        Assert.That(PlayerRequestFile.TryRead("{\"kedLaunch\":\"previewLine\",\"previewLine\":\"line:item\"}", out var preview,out _));
        Assert.That(launch.Accept(preview) && launch.Intent=="previewLine");
    }

    [Test, NonParallelizable]
    public void StudioTcpReportsHomeThenAcknowledgesTextWithoutRevisingTheLine()
    {
        const string key="KED_STUDIO_READING";
        string original=Environment.GetEnvironmentVariable(key);
        using var server=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
        server.Start();
        try
        {
            int port=((System.Net.IPEndPoint)server.LocalEndpoint).Port;
            Environment.SetEnvironmentVariable(key,$"{port}:{Target}:{Project}");
            var launch=TemplateLaunch.Resolve(Args("studioHome"),_folder,Game,"1.0.0");
            using var studio=StudioConnection.Open(_folder,launch);
            Assert.That(studio,Is.Not.Null);
            Assert.That(System.Threading.SpinWait.SpinUntil(server.Pending,3000));
            using var client=server.AcceptTcpClient();
            client.ReceiveTimeout=3000;
            using var stream=client.GetStream();
            studio.Display.Surface("home");
            studio.Tick(_=>false);
            var home=LivePreviewServer.Read(stream);
            Assert.That((string)home["mode"]=="home" && (int)home["v"]==2 && (int)home["pid"]==Environment.ProcessId &&
                (string)home["project"]==LivePreviewServer.ProjectKey(_folder) && !launch.First(Project));
            LivePreviewServer.Write(stream, new {});
            studio.Display.Begin(Target);
            studio.Display.Observe(new object(),"cycle","line:cy_meet_004",true,true);
            studio.Tick(_=>false);
            var packet=LivePreviewServer.Read(stream);
            Assert.That((string)packet["mode"],Is.EqualTo("preview"));
            packet["edit"]=1;
            packet["text"]="짧은 봄";
            LivePreviewServer.Write(stream,packet);
            Assert.That(System.Threading.SpinWait.SpinUntil(() =>
            {
                studio.Tick(body=>body=="짧은 봄");
                return studio.Display.Edit==1;
            },2000));
            var applied=LivePreviewServer.Read(stream);
            Assert.That((string)applied["result"]=="applied" && (int)applied["edit"]==1 &&
                        (long)applied["revision"]==(long)packet["revision"]);
            LivePreviewServer.Write(stream,new {});
        }
        finally { Environment.SetEnvironmentVariable(key,original); }
    }

    [Test]
    public void VersionTwoReportsRealPidAndOnlyEditsCurrentRevision()
    {
        var d=new StudioDisplay(Project,"path",Target,Environment.ProcessId);
        JObject Read() => JObject.FromObject(d.Snapshot());
        d.Surface("home");
        var home=Read();
        Assert.That((int)home["pid"],Is.EqualTo(Environment.ProcessId));
        Assert.That((int)home["v"]==2 && (string)home["mode"]=="home" && !(bool)home["editable"]);
        d.Surface("home");
        Assert.That(JToken.DeepEquals(Read(),home));
        d.Begin(Project);
        d.Surface("stand");
        Assert.That((string)Read()["mode"],Is.EqualTo("stand"));
        d.Begin(Target);
        d.Observe(new object(),"cycle","line:a",true,true);
        var edit=Read();
        edit["edit"]=1;
        edit["text"]="편지";
        d.Apply(edit, text=>text=="편지");
        Assert.That((string)Read()["result"]=="applied" && (int)Read()["edit"]==1 &&
                    (long)Read()["revision"]==(long)edit["revision"]);
        d.Apply(edit,_=>throw new Exception("duplicate"));
        d.Reject();
        d.Surface("home");
        Assert.That((string)Read()["mode"],Is.EqualTo("error"));
    }
}
