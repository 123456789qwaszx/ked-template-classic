using System.IO;
using System.Text;
using Newtonsoft.Json;

// 툴은 마지막으로 완료된 줄만 읽는다. 실제 재생 중에는 메모리에만 기록한다.
public static class PlayerTraceFile
{
    public const string Name = "player-trace.json";

    public static void Write(string projectFolder, LinePlaybackTrace.Report report)
    {
        string path = Path.Combine(projectFolder, Name);
        string temp = path + "." + report.traceId + ".tmp";
        var settings = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore };
        string json = JsonConvert.SerializeObject(report, Formatting.Indented, settings);
        try
        {
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }
}
