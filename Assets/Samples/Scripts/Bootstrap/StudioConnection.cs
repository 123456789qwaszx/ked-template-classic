using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Studio가 새로 시작한 프로세스만 연결한다. Tools의 시각 미리보기 연결과 서로 끊지 않는다.
internal sealed class StudioConnection : IDisposable
{
    internal readonly StudioDisplay Display;
    private readonly TcpClient _client = new();
    private volatile bool _closed;
    private object _latest;
    private JObject _pending;
    private readonly int _port;

    internal static StudioConnection Open(string project)
    {
        string setting = Environment.GetEnvironmentVariable("KED_STUDIO_READING");
        if (setting == null) return null;
        string[] parts = setting.Split(':');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int port) || port < 1 || port > 65535 ||
            !Guid.TryParseExact(parts[1], "N", out _) || !Guid.TryParseExact(parts[2], "N", out _))
            return null;
        try
        {
            return new StudioConnection(port, new StudioDisplay(parts[1], LivePreviewServer.ProjectKey(project), parts[2]));
        }
        catch (Exception e) when (e is SocketException || e is IOException || e is PlatformNotSupportedException)
        {
            return null;
        }
    }

    internal StudioConnection(int port, StudioDisplay display)
    {
        Display = display;
        _port = port;
        new Thread(Run) { IsBackground = true, Name = "Ked Studio reading" }.Start();
    }

    // Unity에서 화면을 확인한 뒤에만 새 응답을 내보낸다. 멈춘 화면을 연결 스레드가 대신 확인할 수 없다.
    internal void Tick(Func<string, bool> replace)
    {
        if (_closed) return;
        var pending = Interlocked.Exchange(ref _pending, null);
        if (pending != null)
        {
            try { Display.Apply(pending, replace); }
            catch (Exception) { Dispose(); return; }
        }
        Interlocked.Exchange(ref _latest, Display.Snapshot());
    }

    private void Run()
    {
        try
        {
            _client.Connect(IPAddress.Loopback, _port);
            _client.ReceiveTimeout = _client.SendTimeout = 3000;
            _client.NoDelay = true;
            using var stream = _client.GetStream();
            while (!_closed)
            {
                var snapshot = Interlocked.Exchange(ref _latest, null);
                if (snapshot != null)
                {
                    LivePreviewServer.Write(stream, snapshot);
                    JObject reply = LivePreviewServer.Read(stream);
                    if (reply["edit"] != null) Interlocked.Exchange(ref _pending, reply);
                }
                Thread.Sleep(150);
            }
        }
        catch (Exception e) when (e is IOException || e is SocketException || e is InvalidOperationException ||
                                   e is JsonException || e is ObjectDisposedException || e is ArgumentException)
        {
            // Studio를 닫아도 일반 재생을 계속한다.
        }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        _closed = true;
        _client.Close();
    }
}
