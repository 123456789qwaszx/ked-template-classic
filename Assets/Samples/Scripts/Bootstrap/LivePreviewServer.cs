using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// 프로젝트 잠금을 가진 Player 하나와 로컬 편집기 하나. 작업 스레드는 전송만 맡는다.
// 편집기가 응답 전까지 다음 요청을 합치므로 실행 대기는 한 칸이면 된다.
public sealed class LivePreviewServer : IDisposable
{
    public sealed class Request
    {
        public readonly long Session, Id, Revision, AtUs;
        public readonly string Line;
        internal object Reply;

        internal Request(long session, long id, long revision, string line, long atUs)
        {
            Session = session;
            Id = id;
            Revision = revision;
            Line = line;
            AtUs = atUs;
        }

        public bool IsCancel => Line == null;
    }

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly object _gate = new();
    private readonly string _file;
    private readonly string _token = Guid.NewGuid().ToString("N");
    private readonly Thread _thread;
    private TcpClient _peer;
    private bool _closed;
    private long _serial;
    private long _session;
    private Request _waiting;
    private Request _current;

    internal static string ProjectKey(string project)
    {
        string path = Path.GetFullPath(project).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (Path.DirectorySeparatorChar == '\\')
            path = path.ToUpperInvariant();
        using var hash = SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-", "");
    }

    public static string DiscoveryFile(string project)
    {
        string key = ProjectKey(project);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(home))
            throw new IOException("사용자별 데이터 폴더를 찾지 못했다.");
        return Path.Combine(home, "Ked", "preview", key + ".json");
    }

    public LivePreviewServer(string project)
    {
        _file = DiscoveryFile(project);
        _thread = new Thread(Listen) { IsBackground = true, Name = "Ked live preview" };
        string temp = _file + "." + _token + ".tmp";
        bool published = false;
        try
        {
            _listener.Start(1);
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Directory.CreateDirectory(Path.GetDirectoryName(_file));
            File.WriteAllText(temp, JsonConvert.SerializeObject(new { v = 1, port, token = _token }), new UTF8Encoding(false));
            if (File.Exists(_file))
                File.Delete(_file);
            File.Move(temp, _file);
            published = true;
            _thread.Start();
        }
        catch
        {
            _listener.Stop();
            Delete(temp);
            if (published) Delete(_file);
            throw;
        }
    }

    public bool IsConnected(long session)
    {
        lock (_gate) return session != 0 && session == _session && !_closed;
    }

    // Unity 주 스레드에서 매 프레임 한 번만 꺼낸다. 전환 중이면 꺼내지 않는다.
    public Request Take()
    {
        lock (_gate)
        {
            var request = _waiting;
            _waiting = null;
            return request;
        }
    }

    // 상태 적용 완료를 확인한 뒤에만 응답한다. 종료된 연결의 늦은 완료는 버린다.
    public void Complete(Request request, string error = null, bool partial = false)
    {
        lock (_gate)
        {
            if (request == null || request != _current || request.Reply != null || _closed)
                return;

            request.Reply = new
            {
                type = error != null ? "error" : request.IsCancel ? "cancelled" : "applied",
                id = request.Id, revision = request.Revision, line = request.Line, atUs = request.AtUs,
                partial, error
            };
            Monitor.PulseAll(_gate);
        }
    }

    private void Listen()
    {
        while (true)
        {
            lock (_gate) if (_closed) return;
            try
            {
                using TcpClient client = _listener.AcceptTcpClient();
                lock (_gate)
                {
                    if (_closed) return;
                    _peer = client;
                }
                Serve(client);
            }
            catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException ||
                                      e is InvalidOperationException || e is JsonException || e is ArgumentException ||
                                      e is InvalidCastException || e is OverflowException || e is FormatException)
            {
                // 끊기거나 잘못된 연결은 이 연결만 폐기한다.
            }
            finally
            {
                lock (_gate)
                {
                    _session = 0;
                    _waiting = _current = null;
                    _peer = null;
                }
            }
        }
    }

    private void Serve(TcpClient client)
    {
        client.NoDelay = true;
        client.ReceiveTimeout = client.SendTimeout = 3000;
        using NetworkStream stream = client.GetStream();
        JObject hello = Read(stream);
        if (!Text(hello, "type", "hello") || !Text(hello, "token", _token) || Number(hello, "v") != 1)
            return;

        long session = ++_serial;
        lock (_gate)
        {
            if (_closed || _peer != client) return;
            _session = session;
        }
        Write(stream, new { type = "ready", v = 1, seek = true });
        client.ReceiveTimeout = 15000;
        long last = 0;
        while (true)
        {
            JObject packet = Read(stream);
            if (Text(packet, "type", "ping"))
            {
                Write(stream, new { type = "pong" });
                continue;
            }

            long id = Number(packet, "id");
            long revision = Number(packet, "revision");
            bool cancel = Text(packet, "type", "cancel");
            long at = cancel ? 0 : Number(packet, "atUs");
            string line = packet["line"]?.Type == JTokenType.String ? (string)packet["line"] : null;
            if (id <= last || revision < 0 || at < 0 ||
                (!cancel && (!Text(packet, "type", "seek") || string.IsNullOrWhiteSpace(line) || line.Length > 512)))
                return;

            last = id;
            var request = new Request(session, id, revision, cancel ? null : line, at);
            lock (_gate)
            {
                if (_closed || session != _session) return;
                _waiting = _current = request;
                while (!_closed && request.Reply == null)
                {
                    Monitor.Wait(_gate, 100);
                    // 응답 전에는 다른 패킷을 받지 않는다. 연결이 끊겼으면 주 스레드를 기다리지 않는다.
                    if (_closed || session != _session || client.Client.Poll(0, SelectMode.SelectRead))
                        return;
                }
                if (_closed) return;
                _current = null;
            }
            Write(stream, request.Reply);
        }
    }

    private static bool Text(JObject packet, string name, string value) =>
        packet[name]?.Type == JTokenType.String && (string)packet[name] == value;

    private static long Number(JObject packet, string name) =>
        packet[name]?.Type == JTokenType.Integer ? (long)packet[name] : -1;

    // 앞 두 바이트는 본문의 UTF-8 바이트 수(상위부터). 한 패킷은 최대 4 KiB.
    internal static JObject Read(Stream stream)
    {
        int high = stream.ReadByte();
        int low = stream.ReadByte();
        int length = (high << 8) | low;
        if (length < 1 || length > 4096)
            throw new IOException("잘못된 패킷 크기");
        byte[] data = new byte[length];
        int read = 0;
        while (read < length)
        {
            int count = stream.Read(data, read, length - read);
            if (count == 0) throw new EndOfStreamException();
            read += count;
        }
        using var reader = new JsonTextReader(new StringReader(new UTF8Encoding(false, true).GetString(data)))
            { DateParseHandling = DateParseHandling.None, MaxDepth = 4 };
        var packet = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (reader.Read()) throw new IOException("패킷 뒤에 데이터가 남았다.");
        return packet;
    }

    internal static void Write(Stream stream, object value)
    {
        byte[] data = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value));
        if (data.Length > 4096) throw new IOException("응답이 너무 길다.");
        byte[] frame = new byte[data.Length + 2];
        frame[0] = (byte)(data.Length >> 8);
        frame[1] = (byte)data.Length;
        Buffer.BlockCopy(data, 0, frame, 2, data.Length);
        stream.Write(frame, 0, frame.Length);
    }

    // 일반 재생 요청이 우선이다. 아직 꺼내지 않은 바늘도 그 요청 뒤에 실행되지 않게 한다.
    public void Disconnect()
    {
        TcpClient peer;
        lock (_gate)
        {
            peer = _peer;
            _peer = null;
            _session = 0;
            _waiting = _current = null;
            Monitor.PulseAll(_gate);
        }
        peer?.Close();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed) return;
            _closed = true;
        }
        _listener.Stop();
        Disconnect();
        Delete(_file);
    }

    private static void Delete(string path)
    {
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
    }
}
