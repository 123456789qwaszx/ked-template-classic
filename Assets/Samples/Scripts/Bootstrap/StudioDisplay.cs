using System;
using Newtonsoft.Json.Linq;

// Unity 주 스레드 전용. 같은 ID로 분기를 돌아와도 대기 중인 화면 객체가 다르면 새 표시다.
internal sealed class StudioDisplay
{
    private readonly string _session, _project;
    private string _request, _story, _line, _mode, _result;
    private long _revision, _edit;
    private bool _editable;
    private object _current, _previous;

    internal StudioDisplay(string session, string project, string request)
    {
        _session = session;
        _project = project;
        Begin(request);
    }

    internal void Begin(string request)
    {
        _request = Guid.TryParseExact(request, "N", out _) ? request : null;
        if (_current != null) _previous = _current;
        Set(null, null, null, "idle", false);
    }

    internal void Reject() => Set(null, null, null, "error", false);

    internal void Observe(object display, string story, string line, bool preview, bool editable)
    {
        if (_request == null || _mode == "error") return;
        if (display == null || ReferenceEquals(display, _previous) || string.IsNullOrEmpty(story) ||
            string.IsNullOrEmpty(line) || !line.StartsWith("line:", StringComparison.Ordinal) || line.Length <= 5)
        {
            if (_current != null) Set(null, null, null, "idle", false);
            return;
        }
        string mode = preview ? "preview" : "play";
        if (ReferenceEquals(display, _current) && story == _story && line == _line && mode == _mode &&
            editable == _editable) return;
        _previous = null;
        Set(display, story, line, mode, editable);
    }

    private void Set(object display, string story, string line, string mode, bool editable)
    {
        _current = display;
        _story = story;
        _line = line;
        _mode = mode;
        _editable = editable;
        _revision++;
        _edit = 0;
        _result = null;
    }

    // 표시가 끝난 본문의 교체만 허용한다. 태그·앵커·줄바꿈을 해석하거나 대본을 다시 실행하지 않는다.
    internal void Apply(JObject packet, Func<string, bool> replace)
    {
        if (packet == null || _current == null || !_editable || (string)packet["request"] != _request ||
            (string)packet["session"] != _session || (string)packet["project"] != _project ||
            (string)packet["story"] != _story || (string)packet["line"] != _line ||
            (string)packet["mode"] != _mode || packet["revision"]?.Type != JTokenType.Integer ||
            (long)packet["revision"] != _revision || packet["edit"]?.Type != JTokenType.Integer ||
            (long)packet["edit"] != _edit + 1) return;

        _edit++;
        _result = "rejected";
        string body = packet["text"]?.Type == JTokenType.String ? (string)packet["text"] : null;
        if (string.IsNullOrWhiteSpace(body) || body.Length > 400 || body.IndexOfAny(new[] { '<', '>', '{', '}', '#', '\\' }) >= 0)
            return;
        foreach (char c in body) if (char.IsControl(c)) return;
        if (replace(body)) _result = "applied";
    }

    internal object Snapshot() => new
    {
        v = 1, session = _session, project = _project, request = _request, revision = _revision,
        story = _story, line = _line, mode = _mode, editable = _editable, edit = _edit, result = _result
    };
}
