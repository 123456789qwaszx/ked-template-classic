using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ked.Progression;
using Ked.ProjectUI;
using UnityEngine;

public partial class ClassicBootstrap
{
    private const string ProjectTag = "[프로젝트]";

    private const string LockFileName = "player.lock";
    private ScriptIndex _index;
    private string _previewRoot;

    private const string ScriptFileSuffix = ".yarn";
    private const string MoreMotionsFileSuffix = ".motions.json";

    // <프로젝트>/game 의 절대 경로. null이면 프로젝트 폴더를 읽지 않는다(지금의 길).
    private string _gameFolder;
    private string ScriptFolder => ProjectFilePath.ForIO(_index.Folder);

    private bool ReadsProjectFolder => _gameFolder != null;

    // 쥐고 있는 잠금 파일. 프로젝트 폴더를 읽는 동안 열어 둔다 — null이면 쥐지 않았다.
    private FileStream _projectLock;

    private bool TryResolveProjectFolder()
    {
        try
        {
            string project;
            if (Application.isEditor)
            {
                if (string.IsNullOrWhiteSpace(projectFolder)) return true;
                project = ProjectFilePath.ForIO(Path.GetFullPath(Path.Combine(Application.dataPath, "..", projectFolder)));
                _index = ScriptIndex.Load(project, false);
            }
            else
            {
                _launch = ResolveLaunch(TemplateLaunch.ApplicationArguments(Environment.GetCommandLineArgs()));
                project = ProjectFilePath.ForIO(_launch.Root);
                _index = _launch.Script;
                if (!_launch.Distribution)
                {
                    Directory.CreateDirectory(_launch.StudioFolder);
                    if (!TryHoldProjectLock(_launch.StudioFolder)) return false;
                    _notices.RecordTo(Path.Combine(_launch.StudioFolder, PlayerNotices.RecordFileName));
                    IgnoreRequestFileAsOfNow();
                }
            }
            _gameFolder = Path.Combine(project, "game");
            string assets = Path.Combine(project, ProjectPictures.AssetsFolderName);
            ProjectPictures.UseFolder(assets);
            ProjectSounds.UseFolder(assets);
            return true;
        }
        catch (Exception error)
        {
            Debug.LogError($"{ProjectTag} {error.Message}");
            return false;
        }
    }

    private static TemplateLaunch ResolveLaunch(string[] args)
    {
        TemplateLaunch Resolve() => TemplateLaunch.Resolve(args, "ked-template-classic", Application.version,
            new[] { "studioHome", "distributionHome", "display", "previewStart",
                "previewLine", "seek", "stand", "replaceText" });

        // Studio의 실시간 미리보기 탐색 키는 원래 경로에서 계산된다.
        // Mono가 최초 명세·대본을 열지 못할 때만 같은 프로젝트를 확장 경로로 다시 검증한다.
        try { return Resolve(); }
        catch (IOException e) when (Path.DirectorySeparatorChar == '\\' &&
            (e is DirectoryNotFoundException || e is PathTooLongException))
        {
            int index = Array.IndexOf(args, "--project");
            if (index < 0 || index + 1 >= args.Length) throw;
            string path = ProjectFilePath.ForIO(args[index + 1]);
            if (path == args[index + 1]) throw;
            args[index + 1] = path;
            return Resolve();
        }
    }

    private bool TryHoldProjectLock(string project)
    {
        string path = Path.Combine(project, LockFileName);

        try
        {
            // FileShare.None — 쥐고 있는 동안 남은 이 파일을 읽기로도 쓰기로도 열지 못한다.
            _projectLock = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException error)
        {
            Debug.LogError(
                $"{ProjectTag} 이 프로젝트의 플레이어가 이미 켜져 있다 — 세우지 않는다. " +
                $"켜져 있는 플레이어(또는 유니티 에디터의 재생)를 쓰거나, 그것을 끄고 다시 켠다. ('{path}' — {error.Message})");
            return false;
        }
        catch (Exception error)
        {
            Debug.LogError($"{ProjectTag} 잠금 파일 '{path}'을 쥐지 못했다 — 세우지 않는다. 폴더에 쓸 수 있는지 본다. ({error.Message})");
            return false;
        }
    }

    // 잠금을 놓는다 — 조립 루트가 사라질 때(플레이어를 닫을 때 · 에디터의 재생을 멈출 때).
    private void ReleaseProjectLock()
    {
        _projectLock?.Dispose();
        _projectLock = null;
    }

    private string ProjectSaveRoot()
    {
        string root = _launch?.SaveRoot(Application.persistentDataPath);
        if (root != null) return root;
        _previewRoot = Path.Combine(Application.temporaryCachePath, "ClassicPreview", Guid.NewGuid().ToString("N"));
        return _previewRoot;
    }

    #region 읽기

    private List<ChapterSource> ReadProjectChapters()
    {
        _projectChapterPaths = FindGameFiles(ProgressionFileSuffix);
        ReadGameFile(Path.Combine(ScriptFolder, "index.json"));
        var chapters = new List<ChapterSource>();
        foreach (string id in _index.Chapters)
        {
            string path = Path.Combine(ScriptFolder, id + ProgressionFileSuffix);
            chapters.Add(new ChapterSource(GameFileLabel(path), ReadGameFile(path)));
        }
        return chapters;
    }

    // 공통 로더는 ID로 정렬하므로 목차 순서와 시작점을 각각 복원한다.
    private ScenarioDefinition LoadScenario(IReadOnlyList<ChapterSource> sources)
    {
        var scenario = ProgressionContentLoader.LoadChapters(sources, "story", "스토리");
        if (scenario == null || _index == null) return scenario;
        var ordered = new List<ChapterDefinition>();
        foreach (string id in _index.Chapters)
        {
            if (!scenario.TryGetChapter(id, out var chapter)) return null;
            ordered.Add(chapter);
        }
        return new ScenarioDefinition(scenario.ScenarioId, scenario.DisplayName, _index.StartChapterId, ordered);
    }

    // 대본 — game 아래의 *.yarn 모두. 찾은 자리는 적어 둔다 — 다시 읽기가 그 파일들을 살핀다.
    private List<DialogueScriptAsset> ReadProjectScripts()
    {
        List<DialogueScriptAsset> scripts = new();

        _projectScriptPaths = FindGameFiles(ScriptFileSuffix);

        foreach (string path in _projectScriptPaths)
        {
            DialogueScriptAsset script = ReadProjectScript(path);

            if (script != null)
                scripts.Add(script);
        }

        return scripts;
    }

    // 대본 파일 하나를 대본 에셋으로 — 임포터가 Assets 안의 .yarn에 하는 일과 같다(DialogueScriptAsset.FromSource).
    // 굽지 못한 에피소드는 오류로(화면의 알림에도 뜬다 — 그 에피소드는 재생되지 않는다), 알아 둘 것은 경고로 적는다. 읽지 못했으면 null.
    private DialogueScriptAsset ReadProjectScript(string path)
    {
        string source = ReadGameFile(path);

        if (source == null)
            return null;

        string file = GameFileLabel(path);
        List<string> unbaked = new();
        List<string> notes = new();
        DialogueScriptAsset script;

        try
        {
            script = DialogueScriptAsset.FromSource(file, source, unbaked, notes);
        }
        catch (Exception error)
        {
            Debug.LogError($"{ScriptTag} {file} — 굽다 예외: {error}");
            return null;
        }

        foreach (string problem in unbaked)
            Debug.LogError($"{ScriptTag} {problem}");

        foreach (string note in notes)
            Debug.LogWarning($"{ScriptTag} {note}");

        script.name = Path.GetFileNameWithoutExtension(path);
        return script;
    }

    // 모션 — game/motions.json(어휘 몸짓)에 game 아래의 *.motions.json을 자리 순으로 더한다.
    // 같은 이름이 두 파일에 있으면 MotionLibrary.With가 소리 내고 앞의 것을 둔다.
    // 파일이 하나도 없으면 0개로 돈다(모션을 안 쓰는 프로젝트). 돌려주는 값은 TryLoadMotions와 같다 — 다 읽었는가.
    // 찾은 자리는 적어 둔다 — 다시 읽기가 그 파일들을 살핀다.
    private bool TryReadProjectMotions(out MotionLibrary motions)
    {
        motions = MotionLibrary.Empty;

        _projectMotionPaths = FindProjectMotionFiles();

        bool allRead = true;

        foreach (string path in _projectMotionPaths)
        {
            string label = GameFileLabel(path);
            string json = ReadGameFile(path);

            if (json == null || !TryParseMotions(json, label, out MotionLibrary parsed))
            {
                allRead = false;
                continue;
            }

            motions = motions.With(parsed, label);
        }

        return allRead;
    }

    // 이모지 — game/emojis.json 하나. 없으면 0개로 돈다. 돌려주는 값은 TryLoadEmojis와 같다 — 다 읽었는가.
    private bool TryReadProjectEmojis(out EmojiLibrary emojis)
    {
        emojis = EmojiLibrary.Empty;

        _projectEmojiPaths = FindProjectEmojiFiles();

        if (_projectEmojiPaths.Count == 0)
            return true;

        string path = _projectEmojiPaths[0];
        string json = ReadGameFile(path);

        if (json == null)
            return false;

        return TryParseEmojis(json, GameFileLabel(path), out emojis);
    }

    // 모션 파일의 자리 — game/motions.json(있으면)이 맨 앞, 이어서 game 아래의 *.motions.json(자리 순).
    private List<string> FindProjectMotionFiles()
    {
        List<string> paths = new();
        string first = Path.Combine(_gameFolder, MotionLibrary.BundleFileName);

        if (File.Exists(first))
            paths.Add(first);

        paths.AddRange(FindGameFiles(MoreMotionsFileSuffix));
        return paths;
    }

    // 이모지 파일의 자리 — game/emojis.json 하나. 없으면 빈 목록(모션과 같은 꼴로 살피려는 것이다).
    private List<string> FindProjectEmojiFiles()
    {
        List<string> paths = new();
        string path = Path.Combine(_gameFolder, EmojiLibrary.BundleFileName);

        if (File.Exists(path))
            paths.Add(path);

        return paths;
    }

    #endregion

    #region 다시 읽기

    // 다시 읽기가 살피는 파일 — 마지막으로 읽은 때에 찾은 자리(자리 순). 지금 찾은 것과 다르면 파일이 생기거나 없어진 것이다.
    private List<string> _projectMotionPaths = new();
    private List<string> _projectEmojiPaths = new();
    private List<string> _projectScriptPaths = new();
    private List<string> _projectChapterPaths = new();

    // 마지막으로 실은 진행 JSON들의 내용에서 만든 값 — 툴이 같은 내용을 다시 쓴 것인지를 가린다.
    private string _chapterSignature;

    // 파일의 자리 → 마지막으로 읽은 때의 고친 시각. 읽을 때마다 적는다(ReadGameFile).
    private readonly Dictionary<string, DateTime> _gameFileWriteTimes = new(StringComparer.Ordinal);

    /// <summary>
    /// 프로젝트 폴더의 살피기 한 박자 — WatchAuthorAssets가 0.5초마다 부른다. 에디터의 재생과 빌드한 플레이어가 함께 쓴다.
    ///   ① game/을 다시 훑어 바뀐 모션 · 이모지 · 대본을 다시 읽는다(새로 생긴 것 · 없어진 것까지). assets/의 그림도 본다
    ///   ② 진행 JSON이 바뀌었으면 진행을 다시 싣는다
    ///   ③ 툴의 요청 파일이 왔으면 그리로 간다 — 방금 다시 읽은 대본 · 진행으로 간다
    ///   ④ 요청이 없으면: 진행이 바뀌었으면 보던 줄로 돌아가고, 대본 · 모션 · 이모지만 바뀌었으면 지금 줄을 다시 튼다
    /// 못 읽었거나 굽지 못했으면 옛것을 지킨다(까닭은 로그에 — 화면의 알림에도 뜬다). 파일이 다시 바뀌면 다시 읽는다.
    /// </summary>
    private void WatchProjectFolder()
    {
        if (!ReloadProjectContent(out bool reloaded, out bool progressionChanged)) return;

        if (TryFollowRequestFile())
            return;

        if (progressionChanged)
        {
            ReturnAfterProgressionChange();
            return;
        }

        if (reloaded && replayLineWhenAuthorAssetsChange)
            ReplayCurrentLine();
    }

    // 연결 직후와 편집 직후에는 다음 감시 주기까지 기다리지 않고 같은 경로로 읽는다.
    private bool ReloadProjectContent(out bool reloaded, out bool progressionChanged)
    {
        reloaded = progressionChanged = false;
        // 저장 도중 일부 파일만 교체된 상태에서는 기존 대본과 진행을 함께 유지한다.
        try
        {
            if (ScriptFilesChanged())
                _index = ScriptIndex.Load(Path.GetDirectoryName(_gameFolder), false);
        }
        catch (Exception error)
        {
            Debug.LogWarning($"{ProjectTag} 재생본 변경 보류: {error.Message}");
            return false;
        }
        reloaded = ReloadChangedProjectFiles();

        // 그림 — 바뀐 그림은 그것 하나만 다시 읽는다. 새 그림 · 지워진 그림은 목록에 더하고 뺀다.
        bool picturesChanged = ProjectPictures.Rescan();

        // 소리 — 바뀐 소리는 그것 하나만 다시 읽는다. 흐르는 배경 음악은 다음에 부를 때부터 새 소리다.
        if (ProjectSounds.Rescan() || picturesChanged)
        {
            reloaded = true;
            _kedUI?.Flow?.RefreshTitleAssets();
        }

        // 인물의 설정 — character.json이 바뀌었으면 표 둘을 다시 채운다.
        if (ReloadChangedCharacters())
            reloaded = true;
        progressionChanged = ReloadChangedProgression();

        // 바뀐 파일과 새 시각 요청이 같은 박자에 와도 옛 무대를 다시 쓰지 않는다.
        if (reloaded || progressionChanged)
            _linePresentationFlow.InvalidateTimePreview();
        return true;
    }

    // 모션 · 이모지 · 대본 — 바뀐 것을 다시 읽어 넘긴다. 하나라도 넘겼으면 true.
    private bool ReloadChangedProjectFiles()
    {
        // 셋을 먼저 다 본다 — 하나가 바뀌었다고 나머지를 건너뛰지 않는다.
        bool motionsChanged = HaveGameFilesChanged(FindProjectMotionFiles(), _projectMotionPaths);
        bool emojisChanged = HaveGameFilesChanged(FindProjectEmojiFiles(), _projectEmojiPaths);

        bool reloaded = false;

        // 모션은 파일 하나가 바뀌어도 모두 다시 읽어 한 목록으로 합친다(시작할 때와 같은 함수 — TryLoadMotions).
        if (motionsChanged && ReloadMotions())
            reloaded = true;

        if (emojisChanged && ReloadEmojis())
            reloaded = true;

        if (ReloadChangedProjectScripts())
            reloaded = true;

        return reloaded;
    }

    // 대본 — 파일이 생기거나 없어졌으면 목록을 처음부터 다시 세우고, 아니면 바뀐 파일만 다시 굽는다. 하나라도 바꿨으면 true.
    private bool ReloadChangedProjectScripts()
    {
        List<string> found = FindGameFiles(ScriptFileSuffix);

        if (!SameFiles(found, _projectScriptPaths))
        {
            // 새 장면이 생겼거나 파일이 없어졌다(이름을 바꾼 것도 이것이다).
            // 한 파일씩 맞추지 않고 목록을 다시 세운다 — 에피소드 이름이 어느 파일의 것인지가 통째로 달라질 수 있다.
            List<DialogueScriptAsset> scripts = ReadProjectScripts();

            _scripts.Reset(scripts);
            DestroyScriptAssets(scripts);

            // 세워 둔 것이 있으면 그 대본을 다시 싣는다 — 지금 줄을 다시 틀 때 그 에피소드를 찾는다(ClassicBootstrap.Request.cs).
            KeepStandScript();

            Debug.Log(
                $"{ScriptTag} 대본 파일이 생기거나 없어졌다 — 목록을 다시 세웠다" +
                $"(대본 {_scripts.FileCount}개 · 에피소드 {_scripts.EpisodeCount}개).", this);

            return true;
        }

        bool replaced = false;

        foreach (string path in found)
        {
            if (!HasGameFileChanged(path))
                continue;

            DialogueScriptAsset script = ReadProjectScript(path);

            // 읽지 못한 까닭은 ReadProjectScript가 남겼다 — 옛 표를 그대로 쓴다.
            if (script == null)
                continue;

            if (ReplaceDialogueScript(script))
                replaced = true;

            // 대본 목록은 에셋에서 글을 꺼내 쥔다 — 넘기고 난 에셋은 치운다(저장할 때마다 하나씩 쌓이지 않게).
            Destroy(script);
        }

        return replaced;
    }

    private static void DestroyScriptAssets(List<DialogueScriptAsset> scripts)
    {
        foreach (DialogueScriptAsset script in scripts)
            Destroy(script);
    }

    // 진행 JSON이 바뀌었으면 진행을 다시 싣고, 시나리오를 받아 쥔 곳에 넘긴다. 바꿔 들었으면 true.
    // 돌고 있는 챕터는 아직 옛 정의로 돈다 — 부른 쪽이 그 뒤에 장면을 다시 연다(ReturnAfterProgressionChange).
    private bool ReloadChangedProgression()
    {
        if (!HaveGameFilesChanged(FindGameFiles(ProgressionFileSuffix), _projectChapterPaths)
            && !HasGameFileChanged(Path.Combine(ScriptFolder, "index.json")))
            return false;

        List<ChapterSource> chapters = ReadProjectChapters();

        // 툴은 저장할 때마다 같은 내용을 다시 쓰기도 한다 — 내용이 같으면 아무 일도 하지 않는다(재생을 끊지 않는다).
        string signature = SignatureOf(chapters);

        if (signature == _chapterSignature && _scenarioDef.StartChapterId == _index.StartChapterId)
            return false;

        ScenarioDefinition scenario = LoadScenario(chapters);

        // 싣지 못한 챕터가 하나라도 있으면(툴이 쓰는 도중 · 깨진 JSON) 옛 진행을 통째로 지킨다 —
        // 시작할 때는 실리는 챕터만으로 서지만, 재생 중에는 보던 챕터가 빠진 채로 바꿔 들지 않는다.
        if (scenario == null || scenario.Chapters.Count < chapters.Count)
        {
            Debug.LogError($"{ProjectTag} 진행 JSON을 다시 싣지 못했다 — 옛 진행을 그대로 쓴다. 파일이 다시 바뀌면 다시 읽는다.", this);
            return false;
        }

        _scenarioDef = scenario;
        _chapterSignature = signature;

        // 시나리오를 받아 쥔 곳 둘 — 진행 호스트 · 챕터 카드 화면. 받아 쥐는 곳을 더하면 여기에도 더한다.
        _progressionLauncher.UseScenario(scenario);
        _kedUI.Flow.UseStory(scenario);

        Debug.Log($"{ProjectTag} 진행을 다시 읽었다 — 챕터 {scenario.Chapters.Count}개.", this);
        return true;
    }

    // 진행을 바꿔 든 뒤 — 세워 보기 중이면 그대로 둔다. 재생 중이었으면 보던 줄로 돌아간다: 새 진행으로 그 장면을 다시 연다(줄로 가기와 같은 길 — 새 회차).
    // 재생 중이 아니었으면 타이틀로 간다 — 열려 있던 챕터 카드는 옛 목록이다.
    // 재생 중인데 보던 줄이 새 진행에 없으면(그 챕터가 없어졌다) 재생을 끝내고 타이틀로 간다.
    private void ReturnAfterProgressionChange()
    {
        if (!_progressionLauncher.IsRunning)
        {
            _kedUI.Flow.GoToTitle();
            return;
        }

        // 세워 보기는 진행 JSON과 상관없는 장면이다 — 그대로 세워 둔다(세워 보기의 줄은 새 진행에 없다).
        if (_progressionLauncher.IsStandPreview)
            return;

        int shown = _rollbackHistory.Points.Count;

        if (shown > 0)
        {
            string lineId = _rollbackHistory.Points[shown - 1].lineId;
            if (GoToLine(lineId, "진행을 다시 읽음", _progressionLauncher.IsPreview,
                    atUs: _progressionLauncher.PreviewTimeUs))
                return;
        }

        _kedUI.Flow.ExitToTitle();
    }

    // 진행 JSON들의 이름과 글을 이어 만든 값 — 내용이 같으면 같은 값이다.
    private static string SignatureOf(List<ChapterSource> chapters)
    {
        StringBuilder all = new();

        foreach (ChapterSource chapter in chapters)
            all.Append(chapter.Name).Append('\n').Append(chapter.Json).Append('\n');

        return Hash128.Compute(all.ToString()).ToString();
    }

    // 파일의 묶음이 마지막으로 읽은 뒤로 바뀌었는가 — 파일이 생기거나 없어졌거나, 하나라도 고친 시각이 다르다.
    private bool ScriptFilesChanged()
    {
        bool Changed(string file) => !_gameFileWriteTimes.TryGetValue(file, out var seen)
            || !File.Exists(file) || File.GetLastWriteTimeUtc(file) != seen;
        return Changed(Path.Combine(ScriptFolder, "index.json"))
            || !SameFiles(FindGameFiles(ScriptFileSuffix), _projectScriptPaths)
            || !SameFiles(FindGameFiles(ProgressionFileSuffix), _projectChapterPaths)
            || _projectScriptPaths.Exists(Changed) || _projectChapterPaths.Exists(Changed);
    }

    private bool HaveGameFilesChanged(List<string> found, List<string> before)
    {
        bool changed = !SameFiles(found, before);

        // 파일마다 다 본다 — 하나가 바뀌었다고 나머지의 시각을 건너뛰지 않는다.
        foreach (string path in found)
        {
            if (HasGameFileChanged(path))
                changed = true;
        }

        return changed;
    }

    // 두 목록이 같은 파일들인가 — 둘 다 자리 순이라 차례대로 견준다.
    private static bool SameFiles(List<string> a, List<string> b)
    {
        if (a.Count != b.Count)
            return false;

        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    // 파일이 마지막으로 읽은 뒤로 바뀌었는가 — 고친 시각을 견준다. 읽은 적 없는 파일이 생긴 것도 바뀐 것이다. 없는 파일은 false.
    // 바뀐 것을 보면 그 시각을 적는다 — 같은 변화를 두 번 알리지 않는다.
    private bool HasGameFileChanged(string path)
    {
        if (!File.Exists(path))
            return false;

        DateTime writeTime = File.GetLastWriteTimeUtc(path);

        if (_gameFileWriteTimes.TryGetValue(path, out DateTime seen) && seen == writeTime)
            return false;

        _gameFileWriteTimes[path] = writeTime;
        return true;
    }

    #endregion

    #region 인물의 설정

    // 인물의 설정이 드는 표 둘 — 에셋이 아니라 켤 때 짓는 그릇이다. 값은 프로젝트의 character.json에만 있다.
    //   배율 · 자리 → 앵커 커맨드(CharacterRigCommandFactory) · 이모지의 자리 → 이모지 로케이터(EmojiLocatorSystem).
    private RoleAnchorTuningDBSO _roleTuning;
    private EmojiLocatorTuningDBSO _emojiLocatorTuning;

    // 마지막으로 읽은 때의 표식(ProjectCharacters.StampOf)과, 바뀌었으나 아직 받지 않은 표식.
    private string _characterStamp = "";
    private string _pendingCharacterStamp;

    // <프로젝트>/assets/portraits — 프로젝트를 읽지 않으면 null(표는 비고 모두 기본값이다).
    private string ProjectPortraitsFolder => ReadsProjectFolder
        ? Path.Combine(Path.GetDirectoryName(_gameFolder), ProjectPictures.AssetsFolderName, ProjectPictures.PortraitsFolder)
        : null;

    // 표 둘을 짓고 채운다 — 조립할 때 한 번(ClassicBootstrap.Presentation.cs).
    private void CreateCharacterTables()
    {
        _roleTuning = ScriptableObject.CreateInstance<RoleAnchorTuningDBSO>();
        _emojiLocatorTuning = ScriptableObject.CreateInstance<EmojiLocatorTuningDBSO>();

        ReadProjectCharacters();
    }

    // character.json을 모두 읽어 표 둘을 다시 채운다. 깨진 파일은 화면과 기록 파일에 알린다 — 그 인물은 기본값으로 선다.
    private void ReadProjectCharacters()
    {
        string folder = ProjectPortraitsFolder;

        foreach (string problem in ProjectCharacters.Fill(folder, _roleTuning, _emojiLocatorTuning))
            Debug.LogError($"{ProjectTag} {problem}");

        _characterStamp = ProjectCharacters.StampOf(folder);
    }

    // character.json이 바뀌었으면(생기거나 지워진 것도) 다시 읽는다 — 한 박자 동안 그대로일 때(저장하는 중인 파일을 읽지 않는다).
    // 다시 읽었으면 true(지금 줄을 다시 튼다 — 앵커와 이모지의 자리는 세울 때 표를 읽는다).
    private bool ReloadChangedCharacters()
    {
        string now = ProjectCharacters.StampOf(ProjectPortraitsFolder);

        if (now == _characterStamp)
        {
            _pendingCharacterStamp = null;
            return false;
        }

        if (now != _pendingCharacterStamp)
        {
            _pendingCharacterStamp = now;
            return false;
        }

        _pendingCharacterStamp = null;
        ReadProjectCharacters();

        Debug.Log($"{ProjectTag} 인물의 설정(character.json)이 바뀌었다 — 다시 읽었다.", this);
        return true;
    }

    #endregion

    #region 파일

    // game/script 폴더에서 이름이 suffix로 끝나는 파일의 경로 — 자리 순.
    private List<string> FindGameFiles(string suffix)
    {
        List<string> paths = new();

        string folder = ScriptFolder;
        foreach (string path in Directory.GetFiles(folder, "*" + suffix, SearchOption.TopDirectoryOnly))
        {
            // 운영체제의 패턴은 느슨하게 잡을 때가 있다(끝에 글자가 더 붙은 이름) — 끝을 한 번 더 본다.
            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                paths.Add(path);
        }

        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    // 파일의 글. 읽을 때의 고친 시각을 적어 둔다 — 다시 읽기가 그 뒤의 변화를 안다(HasGameFileChanged).
    // 읽지 못하면(툴이 쓰는 도중 · 권한) 까닭을 남기고 null. 그때는 적어 둔 시각을 지운다 — 다음 살피기가 다시 읽어 본다.
    private string ReadGameFile(string path)
    {
        try
        {
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
            return File.ReadAllText(path);
        }
        catch (Exception error)
        {
            _gameFileWriteTimes.Remove(path);
            Debug.LogError($"{ProjectTag} {GameFileLabel(path)}을 읽지 못했다 — {error.Message}");
            return null;
        }
    }

    // game 폴더 아래의 자리('/'로 잇는다 — story/dune_bazaar/a.yarn). 콘솔과 줄의 파일:행에 쓴다.
    private string GameFileLabel(string path)
        => path.Substring(_gameFolder.Length).TrimStart('\\', '/').Replace('\\', '/');

    #endregion
}
