using System;
using System.IO;
using System.Text;

// 독립 실행에서만 공용 자리를 갱신한다. 작품별 실행은 자식 프로세스의 환경으로 구분한다.
internal static class PlayerRegistration
{
    internal const string SkipRegistration = "KED_PLAYER_SKIP_REGISTRATION";

    internal static void Write(string dataPath, string company, string localData)
    {
        if (Environment.GetEnvironmentVariable(SkipRegistration) == "1") return;
        const string suffix = "_Data";
        string data = Path.GetFullPath(dataPath);
        if (!data.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("실행 파일을 찾을 수 없는 데이터 폴더입니다.");

        string executable = data.Substring(0, data.Length - suffix.Length) + ".exe";
        if (!File.Exists(executable)) throw new FileNotFoundException("플레이어 실행 파일이 없습니다.", executable);
        var folder = Path.Combine(localData, company, "programs");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "player.txt");
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, executable, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        finally { File.Delete(temporary); }
    }
}
