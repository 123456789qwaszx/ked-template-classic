using System;
using Request = LivePreviewServer.Request;

// Unity 주 스레드 전용. 장면 전환을 시작한 시점과 줄의 표시가 끝난 시점을 구분한다.
public sealed class LivePreviewPump
{
    private readonly LivePreviewServer _server;
    private readonly Func<Request, bool, bool> _seek;
    private readonly Action _exit;
    private Request _pending;
    private long _owner;
    private long _revision;
    private double _deadline;

    public LivePreviewPump(LivePreviewServer server, Func<Request, bool, bool> seek, Action exit)
    {
        _server = server;
        _seek = seek;
        _exit = exit;
    }

    public bool Pending => _pending != null;

    public void Tick(double now)
    {
        if (_owner != 0 && !_server.IsConnected(_owner))
        {
            EndPreview();
            return;
        }

        if (Pending)
        {
            if (now >= _deadline)
                Finish("줄 표시 시간이 초과되었습니다.");
            return;
        }

        Request request = _server.Take();
        if (request == null || !_server.IsConnected(request.Session))
            return;

        if (request.IsCancel)
        {
            if (_owner == request.Session)
                EndPreview();
            _server.Complete(request);
            return;
        }

        // 같은 줄은 _seek가 돌아오기 전에 Applied가 불릴 수 있다.
        _pending = request;
        _deadline = now + 10;
        try
        {
            if (!_seek(request, request.Session != _owner || request.Revision != _revision))
            {
                Finish("프로젝트에서 요청한 줄로 이동할 수 없습니다.");
                return;
            }
            _owner = request.Session;
            _revision = request.Revision;
        }
        catch
        {
            Finish("줄을 표시하지 못했습니다. Player 로그를 확인해 주세요.");
            throw;
        }
    }

    public void Applied(string line, long atUs, bool partial)
    {
        if (Pending && _pending.AtUs == atUs && (_pending.Line == line || "line:" + _pending.Line == line))
            Finish(null, partial);
    }

    // 일반 재생이나 파일 요청으로 넘어가면 옛 연결을 닫아도 새 재생을 끝내지 않는다.
    public void Release()
    {
        _owner = 0;
        if (Pending)
            Finish("다른 재생 요청으로 미리 보기를 종료했습니다.");
    }

    private void EndPreview()
    {
        Release();
        _exit();
    }

    private void Finish(string error, bool partial = false)
    {
        _server.Complete(_pending, error, partial);
        _pending = null;
    }
}
