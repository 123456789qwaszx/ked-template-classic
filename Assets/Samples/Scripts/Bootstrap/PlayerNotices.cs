using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 알림 — 콘솔에 남는 것을 플레이어의 화면과 기록 파일로도 낸다(docs/PLAN_player.md §5.2 · §7.1의 4번).
///
/// 빌드한 플레이어에는 콘솔이 없다. 굽지 못한 대본 · 못 읽은 파일을 콘솔에만 남기면 창작자는 옛것을 보면서 까닭을 모른다.
///
///   듣는 곳은 하나다 — 유니티의 로그(Application.logMessageReceived).
///   그래서 알리는 쪽(대본 굽기 · 모션 읽기 · 진행 싣기 …)은 지금처럼 Debug.LogError를 부르기만 하면 된다. 이 클래스를 알 필요가 없다.
///
///   화면        오류 · 예외만 띄운다. 닫을 때(F3)까지 남는다 — 스스로 사라지지 않는다.
///               예제 UI에 기대지 않고 그린다(IMGUI) — 프로젝트 폴더가 틀려 아무것도 서지 못한 때에도 떠야 한다.
///   기록 파일   정보 · 경고 · 오류를 모두 적는다. 프로젝트 폴더의 player.log — 켤 때마다 새로 쓴다(RecordTo).
///               프로젝트 폴더를 읽지 않는 때에는 적지 않는다(유니티의 Player.log · 에디터의 콘솔이 있다).
///
/// 조립 루트(SampleBootstrap)가 Awake의 첫 일로 붙인다 — 그 뒤에 나는 오류부터 듣는다.
/// </summary>
public sealed class PlayerNotices : MonoBehaviour
{
    /// <summary>기록 파일의 이름 — 프로젝트 폴더 바로 아래에 둔다.</summary>
    public const string RecordFileName = "player.log";

    private const KeyCode CloseKey = KeyCode.F3;

    // 화면에 보이는 알림의 수. 넘치면 오래된 것부터 접는다(수만 센다 — 글은 기록 파일에 있다).
    private const int MaxShown = 4;

    // 알림 하나에 보이는 줄의 수. 굽지 못한 까닭처럼 긴 것은 앞만 보인다.
    private const int MaxLinesPerNotice = 6;

    private sealed class Notice
    {
        public string Time;
        public string Text;
        public int Times = 1;
    }

    private readonly List<Notice> _shown = new();
    private int _foldedCount;

    // 기록 파일의 자리. null이면 적지 않는다.
    private string _recordPath;
    private string _lastRecorded;

    /// <summary>오류를 화면에 띄우는가. 끄면 기록 파일에만 적는다.</summary>
    public bool ShowOnScreen { get; set; } = true;

    private void OnEnable() => Application.logMessageReceived += OnLog;

    private void OnDisable() => Application.logMessageReceived -= OnLog;

    private void Update()
    {
        if (_shown.Count > 0 && Input.GetKeyDown(CloseKey))
            Clear();
    }

    private void OnDestroy()
    {
        if (_background != null)
            Destroy(_background);

        if (_font != null)
            Destroy(_font);
    }

    /// <summary>화면의 알림을 걷는다. 기록 파일은 그대로다.</summary>
    public void Clear()
    {
        _shown.Clear();
        _foldedCount = 0;
    }

    /// <summary>
    /// 기록 파일을 새로 쓰기 시작한다 — 이 뒤의 로그를 모두 적는다. 지난번의 기록은 지워진다.
    /// 파일을 만들지 못하면 화면에 알리고 기록 없이 돈다.
    /// </summary>
    public void RecordTo(string path)
    {
        string header =
            $"플레이어 기록 — {DateTime.Now:yyyy-MM-dd HH:mm:ss} · 플레이어 {Application.version} · 유니티 {Application.unityVersion}" + Environment.NewLine +
            "정보 · 경고 · 오류를 모두 적는다. 켤 때마다 새로 쓴다." + Environment.NewLine +
            Environment.NewLine;

        try
        {
            File.WriteAllText(path, header);
            _recordPath = path;
            _lastRecorded = null;
        }
        catch (Exception error)
        {
            _recordPath = null;
            Show($"기록 파일 '{path}'을 만들지 못했다 — 화면의 알림만 낸다. ({error.Message})");
        }
    }

    #region 듣기

    internal int ProblemCount { get; private set; }

    // 유니티의 로그 하나. 이 안에서 Debug.Log를 부르면 이 함수로 되돌아온다 — 부르지 않는다.
    private void OnLog(string message, string stackTrace, LogType type)
    {
        Record(message, stackTrace, type);

        if (IsProblem(type))
        {
            ProblemCount++;
            Show(message);
        }
    }

    private static bool IsProblem(LogType type)
        => type == LogType.Error || type == LogType.Exception || type == LogType.Assert;

    private static string LabelOf(LogType type)
    {
        switch (type)
        {
            case LogType.Log: return "정보";
            case LogType.Warning: return "경고";
            case LogType.Exception: return "예외";
            default: return "오류";
        }
    }

    #endregion

    #region 기록 파일

    private void Record(string message, string stackTrace, LogType type)
    {
        if (_recordPath == null)
            return;

        string body = $"{LabelOf(type)}  {message}";

        // 예외는 난 자리(스택)까지 적는다 — 프로그래머가 본다.
        if (type == LogType.Exception && !string.IsNullOrEmpty(stackTrace))
            body += "\n" + stackTrace.TrimEnd();

        // 같은 줄이 이어지면 한 번만 적는다(0.5초마다 다시 읽어 보는 파일이 기록을 채우지 않게).
        if (body == _lastRecorded)
            return;

        _lastRecorded = body;

        // 여러 줄인 글은 둘째 줄부터 들여 쓴다 — 시각이 줄 머리에 있는 줄이 로그 하나의 시작이다.
        string indented = body.Replace("\r\n", "\n").Replace("\n", Environment.NewLine + "            ");
        string entry = $"[{DateTime.Now:HH:mm:ss}] {indented}{Environment.NewLine}";

        try
        {
            File.AppendAllText(_recordPath, entry);
        }
        catch (Exception error)
        {
            // 적지 못했다 — 기록을 그만두고 화면에 알린다(로그로 알리면 여기로 되돌아온다).
            string path = _recordPath;
            _recordPath = null;
            Show($"기록 파일 '{path}'에 적지 못했다 — 기록을 그만둔다. ({error.Message})");
        }
    }

    #endregion

    #region 화면

    private void Show(string message)
    {
        if (!ShowOnScreen)
            return;

        string text = Shorten(message);

        // 같은 문제가 이어지면 줄을 늘리지 않고 횟수만 센다.
        if (_shown.Count > 0 && _shown[_shown.Count - 1].Text == text)
        {
            _shown[_shown.Count - 1].Times++;
            return;
        }

        _shown.Add(new Notice { Time = DateTime.Now.ToString("HH:mm:ss"), Text = text });

        if (_shown.Count > MaxShown)
        {
            _shown.RemoveAt(0);
            _foldedCount++;
        }
    }

    private static string Shorten(string message)
    {
        string text = (message ?? "").Replace("\r\n", "\n");
        string[] lines = text.Split('\n');

        if (lines.Length <= MaxLinesPerNotice)
            return text;

        return string.Join("\n", lines, 0, MaxLinesPerNotice) + $"\n  … ({lines.Length - MaxLinesPerNotice}줄 더)";
    }

    private Texture2D _background;
    private Font _font;
    private GUIStyle _boxStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _textStyle;
    private GUIStyle _hintStyle;

    private void OnGUI()
    {
        if (_shown.Count == 0)
            return;

        // IMGUI의 글자는 창 크기를 따라오지 않는다 — 창 높이에 맞춰 잡는다.
        int fontSize = Mathf.Clamp(Screen.height / 45, 13, 30);
        PrepareStyles(fontSize);

        float margin = fontSize;
        float width = Mathf.Min(Screen.width - margin * 2f, fontSize * 60f);

        GUILayout.BeginArea(new Rect(margin, margin, width, Screen.height - margin * 2f));
        GUILayout.BeginVertical(_boxStyle);

        int total = _shown.Count + _foldedCount;

        GUILayout.Label(
            _foldedCount > 0
                ? $"문제 {total}건 (앞의 {_foldedCount}건은 접었다) — F3을 누르면 닫는다"
                : $"문제 {total}건 — F3을 누르면 닫는다",
            _titleStyle);

        foreach (Notice notice in _shown)
        {
            GUILayout.Label(
                notice.Times > 1
                    ? $"{notice.Time}  {notice.Text}  (×{notice.Times})"
                    : $"{notice.Time}  {notice.Text}",
                _textStyle);
        }

        GUILayout.Label($"모두 적힌 곳 — {_recordPath ?? Application.consoleLogPath}", _hintStyle);

        GUILayout.EndVertical();
        GUILayout.EndArea();
    }

    private void PrepareStyles(int fontSize)
    {
        if (_boxStyle == null)
        {
            _background = new Texture2D(1, 1);
            _background.SetPixel(0, 0, new Color(0.08f, 0.05f, 0.05f, 0.88f));
            _background.Apply();

            // 운영체제의 한글 글꼴을 쓴다 — IMGUI의 기본 글꼴에 한글이 있다고 믿지 않는다.
            _font = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 16);

            _boxStyle = new GUIStyle { padding = new RectOffset(14, 14, 10, 10) };
            _boxStyle.normal.background = _background;

            _titleStyle = TextStyle(new Color(1f, 0.62f, 0.5f), FontStyle.Bold);
            _textStyle = TextStyle(Color.white, FontStyle.Normal);
            _hintStyle = TextStyle(new Color(0.7f, 0.7f, 0.7f), FontStyle.Normal);
        }

        _titleStyle.fontSize = fontSize;
        _textStyle.fontSize = fontSize;
        _hintStyle.fontSize = Mathf.Max(11, fontSize - 3);
    }

    // 글에는 <<at …>> 같은 꺾쇠가 든다 — 서식 태그로 읽지 않게 한다(richText 끔).
    private GUIStyle TextStyle(Color color, FontStyle fontStyle)
    {
        GUIStyle style = new()
        {
            font = _font,
            fontStyle = fontStyle,
            wordWrap = true,
            richText = false,
            margin = new RectOffset(0, 0, 0, 6),
        };

        style.normal.textColor = color;
        return style;
    }

    #endregion
}
