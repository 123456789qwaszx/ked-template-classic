using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// 플레이어를 릴리스의 묶음으로 낸다(docs/PLAN_player.md §5.4) — 메뉴 <c>Ked/Player/릴리스 묶음 만들기</c>.
///
///   1. Windows로 빌드한다                      → Builds/Player/KedPlayer/KedPlayer.exe
///   2. 견본 프로젝트를 실행 파일 곁에 둔다        → Builds/Player/KedPlayer/sample-project/
///      (--project 없이 켠 플레이어가 그것을 튼다 — SampleBootstrap.Project.cs)
///   3. 그 폴더를 zip으로 묶는다                  → Builds/Player/ked-player-v&lt;판&gt;-win-x64.zip
///   4. 저장소 뿌리의 release.json(바탕)에 판 번호 · zip의 이름과 지문을 채운다 → Builds/Player/release.json
///
/// 릴리스에는 zip과 release.json 둘을 붙인다(태그 v&lt;판&gt;). 런처(ked-launcher)는 release.json으로 나머지를 안다 —
/// 꼴은 그 저장소 docs/SPEC.md §1(ked-release/1), 툴 셋과 같은 약속이다.
///
/// 판 번호는 Player Settings의 Version(bundleVersion)이다.
///
/// <b>공개 플레이어에 굽는 것은 저장소에 올라 있는 것뿐이다.</b> Resources 폴더의 것은 쓰든 안 쓰든 모두 빌드에 들어간다 —
/// 작업 사본의 Assets에 Git에 없는 파일(내 PC에만 둔 그림 · 대본)이 있으면 묶기 전에 알리고 멈춘다. 깨끗한 사본에서 짓는다.
/// </summary>
public static class PlayerPackager
{
    private const string MenuPath = "Ked/Player/릴리스 묶음 만들기 (빌드 → zip → release.json)";
    private const string Tag = "[플레이어 묶기]";

    private const string ExecutableName = "KedPlayer.exe";
    private const string SampleFolderName = "sample-project";
    private const string ManifestFileName = "release.json";
    private const string Platform = "win-x64";

    // 견본 프로젝트에서 묶음에 넣지 않는 것 — 플레이어와 툴이 주고받는 파일(PC마다의 것)과 그림을 내는 스크립트(저장소 안에서만 뜻이 있다).
    private static readonly string[] SkippedSampleFiles = { "player.log", "player-request.json", "player-trace.json", "player.lock" };
    private static readonly string[] SkippedSampleFolders = { "art-src" };
    private const string TemporarySuffix = ".tmp";

    // 검사 빌드는 릴리스 출력과 분리한다. 명령줄에서 실패하면 Unity가 0이 아닌 코드로 끝나야 한다.
    [MenuItem("Ked/Player/실시간 시크 검증용 Player 빌드")]
    public static void BuildPreviewCheck()
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string sample = Path.Combine(root, SampleFolderName);
        if (!Directory.Exists(Path.Combine(sample, "game")) || !Directory.Exists(Path.Combine(sample, "assets")))
            throw new DirectoryNotFoundException("검사에 필요한 sample-project의 game과 assets를 확인하세요.");

        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-kedCheckId");
        string id = index < 0 ? Guid.NewGuid().ToString("N") : Guid.ParseExact(args[index + 1], "N").ToString("N");
        string output = Path.Combine(root, "Builds", "PreviewCheck", id);
        if (Directory.Exists(output))
            throw new IOException($"이미 검사 빌드가 있습니다. {output}");
        Directory.CreateDirectory(output);
        string exe = Path.Combine(output, ExecutableName);
        BuildReport build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
            extraScriptingDefines = new[] { "KED_PREVIEW_CHECK" },
        });
        if (build.summary.result != BuildResult.Succeeded || !File.Exists(exe))
            throw new InvalidOperationException($"실시간 시크 검사 빌드 실패 ({build.summary.result})");

        CopySample(sample, Path.Combine(output, SampleFolderName));
        File.WriteAllText(Path.Combine(output, "preview-check.txt"), Application.unityVersion);
        Debug.Log($"[실시간 시크 검사] {exe}");
        if (!Application.isBatchMode)
            EditorUtility.RevealInFinder(exe);
    }

    // template_bundle.py가 검증한 빈 작업 디렉터리에서만 실행한다. 예외는 Unity로 전파한다.
    public static void BuildTemplate()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("batchmode 전용입니다.");
        if (Application.unityVersion != "6000.3.16f1") throw new InvalidDataException("Unity 6000.3.16f1 required.");
        string target = Environment.GetEnvironmentVariable("KED_BUILD_STAGE");
        if (string.IsNullOrEmpty(target) || !Path.IsPathRooted(target) ||
            !Directory.Exists(target) || Directory.EnumerateFileSystemEntries(target).Any())
            throw new InvalidDataException("비어 있는 별도 KED_BUILD_STAGE가 필요합니다.");

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0 || scenes[0] != "Assets/Samples/Scenes/PresentationSample.unity")
            throw new InvalidDataException("시작 씬을 확인하세요.");
        if (!Ked.Samples.UI.Editor.KedUIValidate.Validate(out string message))
            throw new InvalidDataException(message);
        Debug.Log(message);
        string exe = Path.Combine(target, "KedPlayer.exe");
        bool capture = Environment.GetEnvironmentVariable("KED_CAPTURE_TEST") == "1";
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes, locationPathName = exe,
            extraScriptingDefines = capture ? new[] { "KED_CLASSIC_QA" } : Array.Empty<string>(),
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0 || !File.Exists(exe))
            throw new InvalidOperationException($"Windows 빌드 실패 ({report.summary.result})");
        // 검수 빌드에서만 기본 대화창과 구별되는 실제 PNG를 별도 파일로 제공한다.
        if (capture)
        {
            var kit = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(
                "Packages/com.ked.novel-ui/Screens/Play/Sprites/choice_normal.png");
            if (kit == null) throw new InvalidDataException("Missing Ked.NovelUI");
            File.Copy(Path.Combine(kit.resolvedPath, "Screens/Play/Sprites/choice_normal.png"),
                Path.Combine(target, "dialogue-qa.png"));
        }
        Debug.Log($"KED_BUILD_OK {PlayerSettings.bundleVersion} {string.Join(",", scenes)}");
    }

    [MenuItem(MenuPath)]
    public static void Package()
    {
        if (Application.isBatchMode)
        {
            BuildTemplate();
            return;
        }
        string root = Path.GetDirectoryName(Application.dataPath);
        string version = PlayerSettings.bundleVersion;

        if (!Regex.IsMatch(version ?? "", @"^\d+\.\d+\.\d+$"))
        {
            Stop($"판 번호 '{version}'이 0.1.0 꼴이 아니다 — Project Settings → Player → Version을 고친다.");
            return;
        }

        string sample = Path.Combine(root, SampleFolderName);

        if (!Directory.Exists(Path.Combine(sample, "game")))
        {
            Stop($"견본 프로젝트 '{sample}'에 game 폴더가 없다 — 묶음에 실을 견본이 없다.");
            return;
        }

        string manifestTemplate = Path.Combine(root, ManifestFileName);

        if (!File.Exists(manifestTemplate))
        {
            Stop($"저장소 뿌리에 {ManifestFileName}(바탕)이 없다.");
            return;
        }

        if (!ConfirmOnlyTrackedAssets(root))
            return;

        string output = Path.Combine(root, "Builds", "Player");
        string stage = Path.Combine(output, "KedPlayer");

        try
        {
            if (Directory.Exists(stage))
                Directory.Delete(stage, true);

            Directory.CreateDirectory(stage);

            // 1. 빌드 — 빌드 설정에 켜 둔 씬 그대로.
            BuildPlayerOptions options = new()
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = Path.Combine(stage, ExecutableName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);

            if (report.summary.result != BuildResult.Succeeded)
            {
                Stop($"빌드가 끝나지 않았다({report.summary.result}) — 콘솔의 오류를 본다.");
                return;
            }

            // 유니티가 곁에 두는 "배포하지 말 것" 폴더는 뺀다.
            foreach (string folder in Directory.GetDirectories(stage))
            {
                string name = Path.GetFileName(folder);

                if (name.EndsWith("_DoNotShip", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith("_ButDontShipItWithYourGame", StringComparison.OrdinalIgnoreCase))
                {
                    Directory.Delete(folder, true);
                }
            }

            // 2. 견본 프로젝트.
            int sampleFiles = CopySample(sample, Path.Combine(stage, SampleFolderName));

            // 3. zip.
            string asset = $"ked-player-v{version}-{Platform}.zip";
            string zipPath = Path.Combine(output, asset);
            Zip(stage, zipPath);

            // 4. release.json.
            string manifestPath = Path.Combine(output, ManifestFileName);
            string manifest = FillManifest(File.ReadAllText(manifestTemplate), version, asset, Sha256(zipPath));
            File.WriteAllText(manifestPath, manifest, new UTF8Encoding(false));

            long megabytes = new FileInfo(zipPath).Length / (1024 * 1024);

            Debug.Log(
                $"{Tag} v{version} — 묶었다. 릴리스(태그 v{version})에 둘을 붙인다:\n" +
                $"  {zipPath} ({megabytes} MB · 견본의 파일 {sampleFiles}개)\n" +
                $"  {manifestPath}\n" +
                $"지은 커밋: {Git(root, "rev-parse --short HEAD") ?? "(git으로 읽지 못했다)"}");

            EditorUtility.RevealInFinder(zipPath);
        }
        catch (Exception error)
        {
            Stop($"묶지 못했다 — {error.Message}");
            Debug.LogException(error);
        }
    }

    // Assets에 Git에 없는 파일이 있는가 — 있으면 목록을 보이고 묻는다. 그만두면 false.
    //   .git/info/exclude · .gitignore로 가린 파일도 센다(가려도 빌드에는 들어간다).
    private static bool ConfirmOnlyTrackedAssets(string root)
    {
        string listed = Git(root, "-c core.quotepath=false ls-files --others -- Assets");

        if (listed == null)
        {
            return EditorUtility.DisplayDialog(
                "플레이어 묶기",
                "git을 부르지 못해 Assets에 저장소 밖의 파일이 있는지 확인하지 못했다.\n\n" +
                "공개 플레이어에 굽는 것은 저장소에 올라 있는 것뿐이어야 한다 — Resources 폴더의 것은 모두 빌드에 들어간다.",
                "확인했다 — 그래도 묶는다",
                "그만둔다");
        }

        string[] files = listed.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

        if (files.Length == 0)
            return true;

        const int shown = 15;
        string list = string.Join("\n", files.Take(shown)) + (files.Length > shown ? $"\n… 그 밖에 {files.Length - shown}개" : "");

        Debug.LogWarning($"{Tag} Assets에 Git에 없는 파일 {files.Length}개:\n" + string.Join("\n", files));

        // 처음 고르는 단추(Enter)가 그만두기다.
        return !EditorUtility.DisplayDialog(
            "플레이어 묶기 — Assets에 Git에 없는 파일이 있다",
            $"Assets에 저장소에 올리지 않은 파일이 {files.Length}개 있다(전체 목록은 콘솔):\n\n{list}\n\n" +
            "Resources 폴더의 것은 쓰든 안 쓰든 모두 빌드에 들어간다 — 내 PC에만 둔 그림 · 대본이 공개 플레이어에 실린다.\n" +
            "깨끗한 사본(git worktree · 새로 받은 폴더)에서 묶는다.",
            "그만둔다",
            "목록을 확인했다 — 그래도 묶는다");
    }

    // 견본 프로젝트를 복사한다 — PC마다의 파일과 임시 파일은 뺀다. 복사한 파일의 수를 돌려준다.
    private static int CopySample(string source, string destination)
    {
        int count = 0;

        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = file.Substring(source.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string[] parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (parts.Length == 1 && SkippedSampleFiles.Contains(parts[0], StringComparer.OrdinalIgnoreCase))
                continue;

            if (SkippedSampleFolders.Contains(parts[0], StringComparer.OrdinalIgnoreCase))
                continue;

            if (relative.EndsWith(TemporarySuffix, StringComparison.OrdinalIgnoreCase))
                continue;

            string target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(file, target, true);
            count++;
        }

        return count;
    }

    // 폴더의 내용을 zip으로 — 폴더 자신은 넣지 않는다(풀면 곧바로 KedPlayer.exe가 보인다). 항목의 이름은 '/'로 적는다.
    private static void Zip(string folder, string zipPath)
    {
        if (File.Exists(zipPath))
            File.Delete(zipPath);

        using FileStream stream = new(zipPath, FileMode.CreateNew);
        using ZipArchive archive = new(stream, ZipArchiveMode.Create);

        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
        {
            string name = file.Substring(folder.Length)
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Replace('\\', '/');

            ZipArchiveEntry entry = archive.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);

            using Stream output = entry.Open();
            using FileStream input = File.OpenRead(file);
            input.CopyTo(output);
        }
    }

    private static string Sha256(string path)
    {
        using SHA256 sha = SHA256.Create();
        using FileStream stream = File.OpenRead(path);
        return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
    }

    // 바탕의 release.json을 채운다 — "version": "0.0.0" → 판 번호, {version} → 판 번호, zip의 이름 뒤에 지문을 더한다.
    // 글로 다룬다 — 바탕의 다른 칸과 차례를 그대로 둔다.
    private static string FillManifest(string template, string version, string asset, string sha256)
    {
        const string versionLine = "\"version\": \"0.0.0\"";
        string templateAsset = "\"asset\": \"" + asset.Replace(version, "{version}") + "\"";

        if (!template.Contains(versionLine) || !template.Contains(templateAsset))
            throw new InvalidDataException($"{ManifestFileName}(바탕)에 {versionLine} 또는 {templateAsset}이 없다.");

        return template
            .Replace(versionLine, $"\"version\": \"{version}\"")
            .Replace(templateAsset, $"\"asset\": \"{asset}\",\n      \"sha256\": \"{sha256}\"");
    }

    // git을 불러 표준 출력을 받는다. 부르지 못했거나 실패하면 null.
    private static string Git(string root, string arguments)
    {
        try
        {
            ProcessStartInfo info = new("git", arguments)
            {
                WorkingDirectory = root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };

            using Process process = Process.Start(info);

            if (process == null)
                return null;

            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 ? output.Trim() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void Stop(string reason)
    {
        Debug.LogError($"{Tag} {reason}");
        EditorUtility.DisplayDialog("플레이어 묶기", reason, "확인");
    }
}
