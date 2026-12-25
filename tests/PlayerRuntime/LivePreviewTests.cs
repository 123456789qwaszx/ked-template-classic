using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public class LivePreviewTests
{
    private LivePreviewServer _server;
    private string _file, _root;
    private JObject _endpoint;
    private TcpClient _client;
    private NetworkStream Stream => _client.GetStream();

    [SetUp]
    public void Start()
    {
        string root = Path.Combine(Path.GetTempPath(), "프로젝트 " + Guid.NewGuid());
        _root = root;
        TemplateLaunchTests.Prepare(root, false);
        _server = LivePreviewServer.Open(TemplateLaunchTests.Resolve(root, "studioHome"));
        _file = LivePreviewServer.DiscoveryFile(root + Path.DirectorySeparatorChar);
        _endpoint = JObject.Parse(File.ReadAllText(_file));
    }

    [TearDown]
    public void Stop()
    {
        _client?.Dispose();
        _server?.Dispose();
        Directory.Delete(_root, true);
        Assert.That(File.Exists(_file), Is.False);
    }

    private void Connect(bool valid = true)
    {
        _client?.Dispose();
        _client = new TcpClient { ReceiveTimeout = 3000, SendTimeout = 3000, NoDelay = true };
        _client.Connect(IPAddress.Loopback, (int)_endpoint["port"]);
        Send(new { type = "hello", v = 1, token = valid ? (string)_endpoint["token"] : "wrong" });
        if (valid)
        {
            JObject ready = Receive();
            Assert.That((string)ready["type"], Is.EqualTo("ready"));
            Assert.That((bool)ready["seek"], Is.True);
        }
    }

    private void Send(object packet)
    {
        byte[] body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(packet));
        Stream.WriteByte((byte)(body.Length >> 8));
        Stream.WriteByte((byte)body.Length);
        Stream.Write(body, 0, body.Length);
    }

    private JObject Receive()
    {
        int length = (Stream.ReadByte() << 8) | Stream.ReadByte();
        Assert.That(length, Is.InRange(1, 4096));
        byte[] bytes = new byte[length];
        Stream.ReadExactly(bytes);
        return JObject.Parse(Encoding.UTF8.GetString(bytes));
    }

    private static void Until(Func<bool> condition) => Assert.That(SpinWait.SpinUntil(condition, 3000), Is.True);

    private void Seek(int id, int revision = 1) =>
        Send(new { type = "seek", id, revision, line = "line:db01_023", atUs = 400000L });

    [Test]
    public void ExternalPlaybackDiscardsQueuedSeekAndAllowsNewConnection()
    {
        Connect();
        Seek(1);
        LivePreviewServer.Request request = null;
        Until(() => (request = _server.Take()) != null);
        _server.Disconnect();
        _server.Complete(request);
        Assert.That(_server.IsConnected(request.Session), Is.False);
        Connect();
        Seek(1);
        LivePreviewServer.Request next = null;
        Until(() => (next = _server.Take()) != null);
        Assert.That(next.Session, Is.Not.EqualTo(request.Session));
        _server.Complete(next);
        Assert.That((string)Receive()["type"], Is.EqualTo("applied"));
    }

    [Test]
    public void RejectBadTokenOversizedFramesAndReusedIdsWithoutStoppingListener()
    {
        Connect(false);
        Assert.That(Stream.ReadByte(), Is.EqualTo(-1));
        Connect();
        Stream.WriteByte(0x10);
        Stream.WriteByte(1);
        Assert.That(Stream.ReadByte(), Is.EqualTo(-1));
        Connect();
        Send(new { type = "ping" });
        Assert.That((string)Receive()["type"], Is.EqualTo("pong"));
        Seek(1);
        LivePreviewServer.Request first = null;
        Until(() => (first = _server.Take()) != null);
        _server.Complete(first);
        Assert.That((long)Receive()["id"], Is.EqualTo(1));
        Seek(1);
        Assert.That(Stream.ReadByte(), Is.EqualTo(-1));
        Assert.That(_server.Take(), Is.Null);
    }

    [Test]
    public void WaitForExactApplicationThenReuseUntilRevisionChangesAndCancelOnce()
    {
        Connect();
        int calls = 0, refreshes = 0, exits = 0;
        LivePreviewPump pump = null;
        pump = new LivePreviewPump(_server, (request, refresh) =>
        {
            if (refresh) refreshes++;
            if (++calls > 1) pump.Applied(request.Line, request.AtUs, false);
            return true;
        }, () => exits++);
        Seek(1);
        Until(() => { pump.Tick(0); return pump.Pending; });
        pump.Applied("line:다", 400000, false);
        pump.Applied("line:db01_023", 399999, false);
        Assert.That(pump.Pending, Is.True);
        Assert.That(_client.Available, Is.Zero);
        pump.Applied("line:db01_023", 400000, true);
        JObject reply = Receive();
        Assert.That((string)reply["type"], Is.EqualTo("applied"));
        Assert.That((bool)reply["partial"], Is.True);
        Assert.That((string)reply["line"], Is.EqualTo("line:db01_023"));
        Assert.That((long)reply["atUs"], Is.EqualTo(400000));
        for (int id = 2; id <= 3; id++)
        {
            Seek(id, id - 1);
            Until(() => { pump.Tick(1); return calls == id; });
            Assert.That((long)Receive()["id"], Is.EqualTo(id));
        }
        Assert.That(refreshes, Is.EqualTo(2));
        for (int id = 4; id <= 5; id++)
        {
            Send(new { type = "cancel", id, revision = 2 });
            Until(() => { pump.Tick(2); return _client.Available > 0; });
            Assert.That((string)Receive()["type"], Is.EqualTo("cancelled"));
        }
        Assert.That(exits, Is.EqualTo(1));
    }

    [Test]
    public void InvalidLineAndTimeoutAreErrorsAndNormalPlayOutlivesTheConnection()
    {
        Connect();
        int exits = 0;
        var pump = new LivePreviewPump(_server, (request, _) => request.Id != 1, () => exits++);
        Seek(1);
        Until(() => { pump.Tick(0); return _client.Available > 0; });
        Assert.That((string)Receive()["type"], Is.EqualTo("error"));
        Seek(2);
        Until(() => { pump.Tick(0); return pump.Pending; });
        pump.Tick(11);
        Assert.That((string)Receive()["type"], Is.EqualTo("error"));
        pump.Release();
        Connect();
        Send(new { type = "cancel", id = 1, revision = 0 });
        Until(() => { pump.Tick(12); return _client.Available > 0; });
        Assert.That((string)Receive()["type"], Is.EqualTo("cancelled"));
        Assert.That(exits, Is.Zero);
    }

    [Test]
    public void ReconnectWhileFirstRequestIsHeldDropsItsLateResponse()
    {
        Connect();
        int exits = 0;
        LivePreviewServer.Request first = null;
        var pump = new LivePreviewPump(_server, (request, _) => { first = request; return true; }, () => exits++);
        Seek(1);
        Until(() => { pump.Tick(0); return pump.Pending; });
        Connect();
        Assert.That(_server.IsConnected(first.Session), Is.False);
        _server.Complete(first);
        pump.Tick(1);
        Assert.That(exits, Is.EqualTo(1));
        Seek(1);
        Until(() => { pump.Tick(2); return pump.Pending; });
        pump.Applied("line:db01_023", 400000, false);
        Assert.That((string)Receive()["type"], Is.EqualTo("applied"));
    }
}
