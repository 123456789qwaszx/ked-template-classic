using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Ked.Progression;
using Ked.Progression.Save;

// 저장의 호스트(연출) 겹 회귀 하네스. 저장 정책 자체는 원본 저장소의 tests/ProgressionSave가 본다.
// 연출 기억의 입구(PlaybackMemory)와 그것을 쓰는 두 예제 — 진행 어댑터, 연출 단독 회차 — 를 본다.
internal static class Program
{
    private const string ContentVersion = "test-v1";
    private const string Timestamp = "2026-09-13T00:00:00.0000000Z";
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "save-lifecycle-" + Guid.NewGuid().ToString("N"));
    private static int _passed;
    private static readonly List<string> Failed = new();

    private static string Dir() => Path.Combine(Root, Guid.NewGuid().ToString("N"));
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Throws<T>(Action action) where T : Exception
    { try { action(); } catch (T) { return; } throw new Exception("Expected " + typeof(T).Name); }
    private static Task Run(Action action) { action(); return Task.CompletedTask; }

    private static async Task Until(Func<bool> condition, string what)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > 3000) throw new Exception("시간 초과: " + what);
            await Task.Delay(2);
        }
    }

    private static LineTarget SomeResume() =>
        new() { LineId = "stale", Occurrence = 1 };

    private static async Task Test(string name, Func<Task> body)
    {
        UnityEngine.Debug.Warnings.Clear();
        try { await body(); _passed++; Console.WriteLine("PASS " + name); }
        catch (Exception error) { Failed.Add(name); Console.WriteLine("FAIL " + name + "\n  " + error.Message); }
    }

    private static PlaythroughSave Save(string id, int scene = 1) => new()
    {
        PlaythroughId = id,
        ContentVersion = ContentVersion,
        ChapterId = "chapter",
        CurrentEpisodeId = "scene" + scene,
        Stats = new Dictionary<string, int> { ["score"] = scene },
        SavedAtUtc = Timestamp,
    };

    private static DialogueLogEntry Line(int sequence, string lineId = "line") => new()
    {
        lineId = lineId, lineSequence = sequence, rawText = lineId + sequence,
    };

    private static LineTarget Target(string lineId = "line", int occurrence = 1) =>
        new() { LineId = lineId, Occurrence = occurrence };

    private static ChapterState State(string episode = "scene1") =>
        ChapterState.CreateInitial(Array.Empty<StatDefinition>(), episode);

    private static SaveCoordinator Coordinator(ILocalSaveStore store) => new(store, ContentVersion, () => 0);

    private static ScenarioDefinition Scenario() =>
        new("scenario", "", "chapter", new[]
        {
            new ChapterDefinition("chapter", "", "scene1", null, new[] {
                new EpisodeNode("scene1", "", "node", new[] { EpisodeOption.Choice("다음", "scene2") }),
                new EpisodeNode("scene2", "", "next") }),
        });

    private static SceneCommitResult Completion() => new(State("scene2"), Array.Empty<CommittedChoice>(), Array.Empty<string>());

    private static ProgressionLauncher Launcher(ILocalSaveStore store, ProgressionDriver driver, PresentationRig presentation) =>
        CreateLauncher(driver, Scenario(), Coordinator(store), presentation, new EpisodeScriptRunner());

    private static ProgressionLauncher CreateLauncher(ProgressionDriver driver, ScenarioDefinition scenario,
        SaveCoordinator save, PresentationRig rig, EpisodeScriptRunner episodes)
    {
        ProgressionLauncher launcher = null;
        var bridge = new ProgressionSaveBridge(save, rig.Memory, () => launcher.IsPreview);
        launcher = new ProgressionLauncher(driver, scenario, bridge, episodes);
        return launcher;
    }

    public static async Task<int> Main()
    {
        try
        {
            #region 코덱

            await Test("코덱: 장면·회차·재생 계획이 왕복한다", () => Run(() =>
            {
                var backlog = new[] { Line(0), Line(1, "other") };
                List<DialogueLogEntry> read = PresentationMemory.ReadBacklog(PresentationMemory.Backlog(backlog));
                Check(read.Count == 2 && read[1].lineId == "other" && read[1].lineSequence == 1, "백로그가 왕복하지 않았다");

                string written = PresentationMemory.ResumePoint(Target("L", 2));
                Check(!written.Contains("yarnChoices"), "재개 지점에 걷힌 선택 기록 칸이 실렸다");
                LineTarget plan = PresentationMemory.ReadResumePoint(written);
                Check(plan.LineId == "L" && plan.Occurrence == 2, "재생 계획이 왕복하지 않았다");

                // 저장 호환 — 옛 재개 지점은 yarnChoices 칸을 들고 있을 수 있다. 읽을 때 무시한다.
                LineTarget legacy = PresentationMemory.ReadResumePoint(
                    "{\"target\":{\"lineId\":\"old\",\"occurrence\":3},\"yarnChoices\":[{\"lineIndex\":0,\"optionCount\":0,\"selectedOptionIndex\":1,\"selectedOptionLineId\":\"x\"}]}");
                Check(legacy.LineId == "old" && legacy.Occurrence == 3, "옛 재개 지점(yarnChoices 포함)을 읽지 못했다");

                Check(PresentationMemory.ReadBacklog("").Count == 0, "빈 문자열은 빈 기록이어야 한다");
            }));

            await Test("코덱: 깨진 문자열과 잘못된 백로그 순번은 거부된다", () => Run(() =>
            {
                Throws<InvalidDataException>(() => PresentationMemory.ReadResumePoint(""));
                Throws<InvalidDataException>(() => PresentationMemory.ReadResumePoint("{not json"));
                Throws<InvalidDataException>(() => PresentationMemory.ReadResumePoint("{\"target\":{\"nodeName\":\"n\",\"lineId\":\"\",\"occurrence\":1}}"));
                Throws<InvalidDataException>(() => PresentationMemory.ReadResumePoint("{\"target\":{\"nodeName\":\"n\",\"lineId\":\"l\",\"occurrence\":0}}"));
                Throws<InvalidDataException>(() => PresentationMemory.ReadBacklog(PresentationMemory.Backlog(new[] { Line(1), Line(1) })));
                Throws<InvalidDataException>(() => PresentationMemory.ReadBacklog(PresentationMemory.Backlog(new[] { Line(2), Line(1) })));
            }));

            #endregion

            #region 브리지

            await Test("브리지: 장면 경계에서 호스트 상태를 싣는다", () => Run(() =>
            {
                var store = new LocalFileSaveStore(Dir());
                var presentation = new PresentationRig();
                var save = Coordinator(store);
                var bridge = new ProgressionSaveBridge(save, presentation.Memory, () => false);

                presentation.Show("old-line");
                presentation.OpenAndTakeResume();

                save.BeginNewPlaythrough();
                bridge.EnterScene("chapter", State());
                presentation.Show("new-line");
                bridge.CommitScene("chapter", Completion(), SceneRunOutcome.SceneEnded);

                PlaythroughSave snapshot = store.LoadActive();
                SceneRecord scene = snapshot.Scenes.Single();

                Check(scene.Checkpoint.HostSerialStart == 1, "진입 경계가 백로그 순번으로 실리지 않았다");
                Check(scene.HostSerialEnd == 2, "확정 경계가 백로그 순번으로 실리지 않았다");
                Check(scene.HostState == "", "장면 HostState 칸은 비어야 한다(단위의 Yarn 선택 기록은 걷혔다)");
                List<DialogueLogEntry> saved = PresentationMemory.ReadBacklog(snapshot.HostState);
                Check(saved.Count == 2 && saved[0].lineId == "old-line" && saved[1].lineId == "new-line", "회차 백로그가 실리지 않았다");
            }));

            #endregion

            await Test("슬롯: 생성·덮어쓰기·복원은 기존 줄 형식과 등장 순번을 유지한다", async () =>
            {
                var store = new LocalFileSaveStore(Dir());
                var driver = new ProgressionDriver();
                var rig = new PresentationRig();
                var launcher = Launcher(store, driver, rig);
                var bridge = launcher.Saves;
                var manual = new ManualSaveFlow(bridge, new SaveSlotService(store, ContentVersion),
                    new PlaythroughForkService(store, ContentVersion), launcher);
                launcher.StartNew();
                bridge.EnterScene("chapter", State());
                string source = store.ActiveId;
                Check(!manual.TryCreate(), "대사 없는 슬롯 생성");
                rig.Show("a");
                Check(manual.TryCreate(), "첫 슬롯 생성 실패");
                var entry = store.LoadSaveSlotIndex().Slots.Single();
                rig.Show("a");
                driver.PendingPath = new[] { new CommittedChoice("scene1", 0) };
                manual.AllowManualSave = () => false;
                Check(!manual.TryOverwrite(entry.Id), "제한된 덮어쓰기");
                new ActiveResumeSaveFlow(bridge, launcher).Update();
                string line = "{\"target\":{\"lineId\":\"a\",\"occurrence\":2}}";
                Check(store.LoadActive().PendingLoad.HostState == line, "수동 저장 설정이 이어하기에 간섭했다");
                manual.AllowManualSave = null;
                Check(manual.TryOverwrite(entry.Id), "덮어쓰기 실패");
                Check(store.LoadSaveSlot(entry.Id).LoadPlan.HostState == line, "기존 형식이 바뀌었다");
                Check(!manual.TryOverwrite("unknown"), "없는 슬롯에 기록했다");
                int changes = 0;
                Check(await manual.LoadAsync(entry.Id, () => changes++), "복원 실패");
                Check(changes == 1 && store.ActiveId != source && store.ListPlaythroughIds().Count == 2, "회차 분기 실패");
                Check(driver.LastRestorePath.Single().OptionIndex == 0 &&
                    rig.OpenAndTakeResume()?.Occurrence == 2, "선택 경로나 재등장 좌표 손실");
                Check(store.LoadSaveSlotIndex().Slots.Single().Id == entry.Id, "원본 슬롯 변경");
            });

            await Test("슬롯: 이전 저장의 줄과 백로그를 읽고 손상된 본문은 정지 전에 거부한다", async () =>
            {
                var store = new LocalFileSaveStore(Dir());
                var driver = new ProgressionDriver();
                int stops = 0;
                driver.OnStop = () => { stops++; return Task.CompletedTask; };
                var rig = new PresentationRig();
                var launcher = Launcher(store, driver, rig);
                launcher.StartNew();
                launcher.Saves.EnterScene("chapter", State());
                var slots = new SaveSlotService(store, ContentVersion);
                var manual = new ManualSaveFlow(launcher.Saves, slots,
                    new PlaythroughForkService(store, ContentVersion), launcher);
                var entry = slots.Create(launcher.Saves.Coordinator.Capture(), Array.Empty<CommittedChoice>(),
                    "{\"target\":{\"lineId\":\"old\",\"occurrence\":3},\"yarnChoices\":[]}", "옛 대사");
                var data = slots.Load(entry.Id);
                data.HostState = "{\"backlog\":[{\"lineId\":\"before\",\"lineSequence\":0,\"rawText\":\"기록\"}]}";
                store.WriteSaveSlot(entry, data);
                Check(manual.CanLoad(entry.Id) && await manual.LoadAsync(entry.Id), "이전 형식 읽기 실패");
                Check(rig.OpenAndTakeResume()?.Occurrence == 3 && rig.Backlog.Entries.Single().rawText == "기록",
                    "이전 대사 위치 또는 백로그 손실");
                string active = store.ActiveId;
                data.LoadPlan.HostState = "{broken";
                store.WriteSaveSlot(entry, data);
                Check(!manual.CanLoad(entry.Id) && !await manual.LoadAsync(entry.Id), "깨진 줄 허용");
                Check(stops == 1 && store.ActiveId == active && rig.Backlog.Entries.Count == 1,
                    "검증 실패가 재생 중인 회차에 영향을 주었다");
            });

            await Test("슬롯: 손상된 목록을 신규 저장 가능한 빈 목록으로 열지 않는다", () => Run(() =>
            {
                string root = Dir();
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, "save-slots.json"), "{broken");
                var store = new LocalFileSaveStore(root);
                var launcher = Launcher(store, new ProgressionDriver(), new PresentationRig());
                var manual = new ManualSaveFlow(launcher.Saves, new SaveSlotService(store, ContentVersion),
                    new PlaythroughForkService(store, ContentVersion), launcher);
                Check(!manual.TryReadSlots(out var slots) && slots.Count == 0, "손상된 목록을 정상으로 표시");
            }));

            await Test("빠른 저장: 한 건만 교체하고 수동 슬롯과 활성 회차는 유지한다", () => Run(() =>
            {
                string root = Dir();
                var store = new LocalFileSaveStore(root);
                var rig = new PresentationRig();
                var launcher = Launcher(store, new ProgressionDriver(), rig);
                var fork = new PlaythroughForkService(store, ContentVersion);
                var quick = new ClassicQuickSave(root, store, ContentVersion, fork, launcher);
                var slots = new SaveSlotService(store, ContentVersion);
                var manual = new ManualSaveFlow(launcher.Saves, slots, fork, launcher);
                Check(!quick.CanSave && !quick.CanLoad && !quick.TrySave(), "타이틀에서 빠른 저장 허용");
                launcher.StartNew();
                launcher.Saves.EnterScene("chapter", State());
                string active = store.ActiveId;
                Check(!quick.TrySave() && !quick.Exists, "표시한 줄이 없는데 빠른 기록을 만들었다");
                rig.Show("a");
                Check(quick.TrySave() && quick.Entry.Preview == "a 대사" && slots.Slots.Count == 0,
                    "빠른 기록의 대사가 다르거나 수동 슬롯이 생겼다");
                string key = quick.Entry.DataKey;
                Check(manual.TryCreate(), "수동 슬롯 생성 실패");
                var entry = slots.Slots.Single();
                rig.Show("b");
                Check(quick.TrySave() && quick.Entry.DataKey != key && quick.Entry.Preview == "b 대사",
                    "빠른 기록 교체 실패");
                Check(store.ActiveId == active && slots.Slots.Single().DataKey == entry.DataKey &&
                    slots.Load(entry.Id).LoadPlan.HostState == PresentationMemory.ResumePoint(Target("a")),
                    "빠른 저장이 회차나 수동 슬롯을 바꿨다");
            }));

            await Test("빠른 저장: 교체 전의 확인과 전환 중 연타를 거부하고 선택 경로와 등장 순번을 복원한다", async () =>
            {
                string root = Dir();
                var store = new LocalFileSaveStore(root);
                var rig = new PresentationRig();
                var driver = new ProgressionDriver();
                var launcher = Launcher(store, driver, rig);
                var quick = new ClassicQuickSave(root, store, ContentVersion,
                    new PlaythroughForkService(store, ContentVersion), launcher);
                launcher.StartNew();
                launcher.Saves.EnterScene("chapter", State());
                string active = store.ActiveId;
                rig.Show("a");
                Check(quick.TrySave(), "첫 저장 실패");
                string previous = quick.Entry.DataKey;
                rig.Show("a");
                driver.PendingPath = new[] { new CommittedChoice("scene1", 0) };
                Check(quick.TrySave(), "교체 실패");
                string current = quick.Entry.DataKey;
                int starts = 0;
                Check(!await quick.LoadAsync(() => starts++, previous) && starts == 0 && store.ActiveId == active,
                    "확인한 뒤 바뀐 기록을 열었다");

                var stop = new TaskCompletionSource<bool>();
                driver.OnStop = () => stop.Task;
                var load = quick.LoadAsync(() => starts++, current);
                Check(!quick.CanSave && !quick.CanLoad && !await quick.LoadAsync(() => starts++),
                    "전환 중 중복 요청을 받아들였다");
                stop.SetResult(true);
                Check(await load && starts == 1 && store.ActiveId != active && quick.Entry.DataKey == current,
                    "새 회차로 한 번만 갈라지지 않았거나 빠른 기록이 달라졌다");
                var line = rig.OpenAndTakeResume();
                Check(line?.LineId == "a" && line.Occurrence == 2 && driver.LastRestorePath.Count == 1,
                    "저장된 선택 경로나 줄 순번이 달라졌다");
            });

            await Test("빠른 저장: 버전이 다르거나 손상된 기록은 덮어쓰거나 재생하지 않는다", async () =>
            {
                string root = Dir();
                string path = Path.Combine(root, "classic", "quick.json");
                var store = new LocalFileSaveStore(root);
                var rig = new PresentationRig();
                var driver = new ProgressionDriver();
                var launcher = Launcher(store, driver, rig);
                var fork = new PlaythroughForkService(store, ContentVersion);
                var quick = new ClassicQuickSave(root, store, ContentVersion, fork, launcher);
                launcher.StartNew();
                launcher.Saves.EnterScene("chapter", State());
                rig.Show("a");
                Check(quick.TrySave(), "첫 저장 실패");
                string active = store.ActiveId;
                string original = File.ReadAllText(path);
                int stops = 0;
                driver.OnStop = () => { stops++; return Task.CompletedTask; };
                var incompatible = new ClassicQuickSave(root, store, "other", fork, launcher);
                Check(!incompatible.CanLoad && !incompatible.TrySave() && File.ReadAllText(path) == original,
                    "버전 불일치 기록을 교체했다");
                launcher.PossibleVisits = (_, _, _) => 0;
                Check(!quick.CanLoad && !await quick.LoadAsync() && !quick.TrySave() && File.ReadAllText(path) == original,
                    "도달할 수 없는 줄을 열거나 교체했다");
                launcher.PossibleVisits = null;
                File.WriteAllText(path, "{broken");
                Check(quick.Exists && quick.Entry == null && !quick.CanLoad &&
                    !await quick.LoadAsync() && !quick.TrySave() && File.ReadAllText(path) == "{broken",
                    "손상된 기록을 빈칸으로 취급했다");
                Check(stops == 0 && store.ActiveId == active, "거부한 요청이 현재 재생에 영향을 주었다");
            });

            await Test("빠른 저장: 두 번째 장면에서 저장해도 이전 장면의 백로그가 유지된다", async () =>
            {
                string root = Dir();
                var store = new LocalFileSaveStore(root);
                var rig = new PresentationRig();
                var launcher = Launcher(store, new ProgressionDriver(), rig);
                var quick = new ClassicQuickSave(root, store, ContentVersion,
                    new PlaythroughForkService(store, ContentVersion), launcher);
                launcher.StartNew();
                launcher.Saves.EnterScene("chapter", State());
                rig.Show("before");
                launcher.Saves.CommitScene("chapter", Completion(), SceneRunOutcome.SceneEnded);
                rig.OpenAndTakeResume();
                launcher.Saves.EnterScene("chapter", State("scene2"));
                rig.Show("after");
                Check(quick.TrySave() && await quick.LoadAsync(), "두 번째 장면을 다시 열지 못했다");
                Check(rig.OpenAndTakeResume()?.LineId == "after" && rig.Backlog.Entries.Single().lineId == "before",
                    "저장한 줄 또는 이전 장면의 백로그가 다르다");
            });

            #region 런처

            await Test("런처: 줄 미리 보기는 저장을 보존하고 목표 줄 앞 앵커를 한 번만 재생한다", async () =>
            {
                var store = new LocalFileSaveStore(Dir());
                store.Create(Save("A"));
                store.SetActive("A");
                var save = Coordinator(store);
                var rig = new PresentationRig();
                var scenario = Scenario();
                var episodes = new EpisodeScriptRunner();
                var launcher = CreateLauncher(new ProgressionDriver(), scenario, save, rig, episodes);
                var bridge = launcher.Saves;
                var manual = new ManualSaveFlow(launcher.Saves, null, null, launcher);
                string Active() => Newtonsoft.Json.JsonConvert.SerializeObject(store.LoadActive());
                launcher.Resume();
                string before = Active();

                await launcher.StartAtAsync(scenario.StartChapter, "scene1", Array.Empty<ScenePathStep>(),
                    "line:x", new[] { "node" }, previewLine: true);
                Check(launcher.IsPreview && launcher.IsLinePreview && !launcher.IsStandPreview && !manual.CanSave, "줄 미리 보기에서 슬롯 저장이 열렸다");
                Check(episodes.Opened.Single() == "node", "조건을 열지 않았다");
                bridge.EnterScene("chapter", State());
                LineTarget target = rig.OpenAndTakeResume();
                Check(target?.LineId == "line:x" && target.Occurrence == 1 && rig.Stage.PlaysPrelude, "줄 시작 연출이 빠졌다");
                rig.Show("line:x");
                new ActiveResumeSaveFlow(bridge, launcher).Update();
                bridge.CommitScene("chapter", Completion(), SceneRunOutcome.SceneEnded);
                Check(before == Active(), "미리 보기가 기존 회차를 바꿨다");
                Check(rig.OpenAndTakeResume() == null, "다음 장면에 미리 보기 예약이 남았다");

                await launcher.StartAtAsync(scenario.StartChapter, "scene1", null, "line:y");
                Check(!launcher.IsPreview && !launcher.IsLinePreview && manual.CanSave && episodes.Opened == null, "일반 회차에 미리 보기 설정이 남았다");
                Check(rig.OpenAndTakeResume()?.LineId == "line:y" && !rig.Stage.PlaysPrelude, "일반 줄 이동이 앞 앵커를 다시 틀었다");
                bridge.EnterScene("chapter", State());
                Check(store.LoadActive().PlaythroughId != "A", "기존 줄 이동이 새 회차를 만들지 않았다");
            });

            await Test("런처: 세워 보기와 줄 미리 보기를 구분하고 유효하지 않은 줄은 전환 전에 거부한다", async () =>
            {
                var store = new LocalFileSaveStore(Dir());
                var launcher = Launcher(store, new ProgressionDriver(), new PresentationRig());
                var chapter = Scenario().StartChapter;
                await launcher.StartPreviewAsync(chapter, stand: false);
                Check(launcher.IsRunning && launcher.IsPreview && !launcher.IsStandPreview && !launcher.IsLinePreview,
                    "목차 미리보기 상태");
                Check(store.LoadActive() == null, "미리보기가 이어하기를 만들었다");
                await launcher.StartPreviewAsync(chapter);
                try
                {
                    await launcher.StartAtAsync(chapter, "scene1", null, " ", previewLine: true);
                    throw new Exception("빈 줄을 받았다");
                }
                catch (ArgumentException) { }
                Check(launcher.IsRunning && launcher.IsStandPreview && !launcher.IsLinePreview && launcher.IsPreview, "세워 보기가 중단되었다");
                await launcher.ExitAsync();
                Check(!launcher.IsPreview && !launcher.IsRunning, "미리 보기가 끝나지 않았다");
            });

            await Test("런처: 같은 시각도 새로 구성하고 일반 미리 보기와 종료 때 시각을 해제한다", async () =>
            {
                var rig = new PresentationRig();
                var store = new LocalFileSaveStore(Dir());
                var launcher = Launcher(store, new ProgressionDriver(), rig);
                var chapter = Scenario().StartChapter;
                var manual = new ManualSaveFlow(launcher.Saves, null, null, launcher);
                var changes = new List<long?>();
                launcher.PreviewTimeChanged += changes.Add;

                foreach (long us in new long[] { 400000, 0, 0 })
                {
                    await launcher.StartAtAsync(chapter, "scene1", null, "line:x", previewLine: true, atUs: us);
                    Check(launcher.IsLinePreview && launcher.PreviewTimeUs == us && !manual.CanSave, "정지 화면에서 회차 저장이 열렸다");
                    Check(rig.OpenAndTakeResume()?.LineId == "line:x" && rig.Stage.PlaysPrelude, "앞 앵커가 빠졌다");
                }
                try
                {
                    await launcher.StartAtAsync(chapter, "scene1", null, "line:x", atUs: 1);
                    throw new Exception("일반 이동에서 시각을 받았다");
                }
                catch (ArgumentException) { }
                Check(launcher.IsRunning && launcher.PreviewTimeUs == 0, "잘못된 이동이 정지 화면을 바꿨다");
                await launcher.StartAtAsync(chapter, "scene1", null, "line:x", previewLine: true);
                Check(launcher.IsLinePreview && launcher.PreviewTimeUs == null, "일반 미리 보기로 돌아오지 않았다");
                await launcher.StartAtAsync(chapter, "scene1", null, "line:x", previewLine: true, atUs: 32);
                await launcher.ExitAsync();
                Check(!launcher.IsPreview && changes.SequenceEqual(new long?[] { 400000, 0, 0, null, 32, null }), "시각 변경 순서가 틀렸다");
            });

            await Test("런처: 정지한 줄의 시각만 바꾸면 회차와 장면 시작 예약을 건드리지 않는다", async () =>
            {
                var rig = new PresentationRig();
                var store = new LocalFileSaveStore(Dir());
                var launcher = Launcher(store, new ProgressionDriver(), rig);
                var chapter = Scenario().StartChapter;
                var changes = new List<long?>();
                launcher.PreviewTimeChanged += changes.Add;
                int calls = 0;
                bool Seek(string id, long us)
                {
                    calls++;
                    return id == "line:x" && us == 800000;
                }

                Check(!launcher.TrySeekPreview("line:x", 800000, Seek), "재생 전에 시각을 바꿨다");
                await launcher.StartAtAsync(chapter, "scene1", null, "line:x", previewLine: true, atUs: 0);
                Check(rig.OpenAndTakeResume()?.LineId == "line:x", "장면 시작 예약이 없다");
                Check(!launcher.TrySeekPreview("line:x", -1, Seek) && calls == 0, "음수 시각이 넘어갔다");
                Check(!launcher.TrySeekPreview("line:y", 800000, Seek) && launcher.PreviewTimeUs == 0, "다른 줄이 시각을 덮었다");
                Check(launcher.TrySeekPreview("line:x", 800000, Seek) && launcher.PreviewTimeUs == 800000, "시각을 갱신하지 않았다");
                Check(launcher.IsLinePreview && launcher.IsRunning && changes.SequenceEqual(new long?[] { 0 }), "장면이 다시 열렸다");
                Check(rig.OpenAndTakeResume() == null, "장면에 시크를 다시 예약했다");

                await launcher.StartAtAsync(chapter, "scene1", null, "line:x", previewLine: true);
                Check(!launcher.TrySeekPreview("line:x", 800000, Seek) && calls == 2, "일반 줄 재생이 정지 화면을 재사용했다");
                await launcher.ExitAsync();
            });

            await Test("런처: 재생 계획이 없으면 장면 루트에서 이어한다", () => Run(() =>
            {
                var store = new LocalFileSaveStore(Dir());
                PlaythroughSave file = Save("A");
                file.HostState = PresentationMemory.Backlog(new[] { Line(0, "old") });
                store.Create(file);
                store.SetActive("A");

                var driver = new ProgressionDriver();
                var presentation = new PresentationRig();
                presentation.Unit.StageResume(SomeResume()); // 앞 실행이 남긴 예약
                Launcher(store, driver, presentation).Resume();

                Check(driver.Starts == 1 && driver.LastRestorePath == null, "루트 이어하기를 장면 중간 복원으로 다뤘다");
                Check(presentation.Backlog.Entries.Single().lineId == "old" && presentation.Backlog.NextLineSequence == 1, "백로그가 복원되지 않았다");
                Check(presentation.OpenAndTakeResume() == null, "옛 재생 계획이 지워지지 않았다");
            }));

            await Test("런처: 빈 경로라도 재생 계획이 있으면 줄 시크를 연다", () => Run(() =>
            {
                var store = new LocalFileSaveStore(Dir());
                PlaythroughSave file = Save("A");
                file.PendingLoad = new SavedLoadPlan { HostState = PresentationMemory.ResumePoint(Target("line", 2)) };
                store.Create(file);
                store.SetActive("A");

                var driver = new ProgressionDriver();
                var presentation = new PresentationRig();
                Launcher(store, driver, presentation).Resume();

                Check(driver.LastRestorePath != null && driver.LastRestorePath.Count == 0, "빈 경로가 루트 이어하기로 뭉개졌다");
                Check(presentation.OpenAndTakeResume()?.Occurrence == 2, "줄 좌표가 올라가지 않았다");
            }));

            await Test("런처: 해당 장면에 없는 줄 또는 불가능한 반복 번호는 거부한다", () => Run(() =>
            {
                var store = new LocalFileSaveStore(Dir());
                var launcher = Launcher(store, new ProgressionDriver(), new PresentationRig());
                launcher.PossibleVisits = (_, _, id) => id == "line" ? 2 : 0;
                var file = Save("A");
                file.PendingLoad = new SavedLoadPlan { HostState = PresentationMemory.ResumePoint(Target("line", 2)) };
                launcher.Saves.ValidateRestore(file);
                file.PendingLoad.HostState = PresentationMemory.ResumePoint(Target("line", 3));
                Throws<InvalidDataException>(() => launcher.Saves.ValidateRestore(file));
                file.PendingLoad.HostState = PresentationMemory.ResumePoint(Target("unknown", 1));
                Throws<InvalidDataException>(() => launcher.Saves.ValidateRestore(file));
            }));

            await Test("런처: 존재하지 않는 선택 경로를 거부한다", () => Run(() =>
            {
                var store = new LocalFileSaveStore(Dir());
                PlaythroughSave file = Save("A");
                file.PendingLoad = new SavedLoadPlan
                {
                    Path = new List<SavedChoice> { new() { FromEpisodeId = "scene1", OptionIndex = 3 } },
                    HostState = PresentationMemory.ResumePoint(Target()),
                };
                store.Create(file);
                store.SetActive("A");

                var driver = new ProgressionDriver();
                Launcher(store, driver, new PresentationRig()).Resume();

                Check(driver.Starts == 0 && store.ActiveId == "A", "없는 선택 경로가 시작됐다");
            }));

            await Test("런처: 깨진 연출 상태는 원본을 보존하고 타이틀에 머문다", () => Run(() =>
            {
                var store = new LocalFileSaveStore(Dir());
                PlaythroughSave file = Save("A");
                file.PendingLoad = new SavedLoadPlan { HostState = "{garbage" };
                store.Create(file);
                store.SetActive("A");

                var driver = new ProgressionDriver();
                var presentation = new PresentationRig();
                var launcher = Launcher(store, driver, presentation);
                launcher.Resume();

                new LocalSaveMaintenance(store).Tick(0);
                Check(driver.Starts == 0 && store.ActiveId == "A", "손상된 회차를 덮어썼다");
                Check(UnityEngine.Debug.Warnings.Count > 0, "경고가 없다");
                Check(presentation.OpenAndTakeResume() == null, "깨진 계획이 올라갔다");
            }));

            await Test("런처: 겹친 전환은 무시되고 이어하기는 로컬에서 시작한다", async () =>
            {
                var driver = new ProgressionDriver { IsRunning = true };
                var stopped = new TaskCompletionSource<bool>(); driver.OnStop = () => stopped.Task;
                var store = new LocalFileSaveStore(Dir());
                store.Create(Save("A"));
                store.SetActive("A");
                var launcher = Launcher(store, driver, new PresentationRig());
                int prepares = 0; Task first = launcher.TransitionAndResumeAsync(() => prepares++);
                await launcher.TransitionAndResumeAsync(() => prepares++);
                stopped.SetResult(true); await first;
                driver.IsRunning = false; launcher.Resume();
                Check(prepares == 1 && driver.Starts == 2, "전환 가드가 깨졌다");
            });

            #endregion

            #region 백로그에서 갈라지기

            await Test("갈라지기 셈법: 줄은 장면 안 등장 순번으로, 물려받는 백로그는 장면 앞까지", () => Run(() =>
            {
                var backlog = new List<DialogueLogEntry> { Line(0, "a"), Line(1, "b"), Line(2, "line"), Line(3, "line"), Line(4, "line") };
                int sceneStart = 2;

                Check(BacklogForkPoints.TryMakeLineTarget(backlog, backlog[3], sceneStart, out LineTarget target), "줄 좌표를 만들지 못했다");
                Check(target.LineId == "line" && target.Occurrence == 2, "같은 줄의 두 번째 등장을 1로 셌다");

                Check(BacklogForkPoints.TryMakeLineTarget(backlog, backlog[2], sceneStart, out target) && target.Occurrence == 1, "첫 등장이 1이 아니다");
                Check(BacklogForkPoints.TryMakeLineTarget(backlog, backlog[4], sceneStart, out target) && target.LineId == "line" && target.Occurrence == 3, "같은 줄 ID의 세 번째 등장을 3으로 세지 않았다(SeekState와 같은 규칙)");

                Check(!BacklogForkPoints.TryMakeLineTarget(backlog, Line(9, "missing"), sceneStart, out _), "백로그에 없는 줄에 좌표를 만들었다");
                Check(!BacklogForkPoints.TryMakeLineTarget(backlog, backlog[1], sceneStart, out _), "장면 앞의 줄에 좌표를 만들었다");

                List<DialogueLogEntry> inherited = BacklogForkPoints.Before(backlog, sceneStart);
                Check(inherited.Count == 2 && inherited[1].lineId == "b", "물려받는 백로그가 장면 앞까지가 아니다");
            }));

            await Test("갈라지기: 완료 장면의 줄에서 새 회차를 열면 런처가 그 줄까지 달린다", () => Run(() =>
            {
                var store = new LocalFileSaveStore(Dir());
                var presentation = new PresentationRig();
                var save = Coordinator(store);
                var bridge = new ProgressionSaveBridge(save, presentation.Memory, () => false);

                // 장면 1: 줄 0,1 — 장면 2: 줄 2
                save.BeginNewPlaythrough();
                presentation.OpenAndTakeResume();
                bridge.EnterScene("chapter", State());
                presentation.Show("line");
                presentation.Show("line");
                bridge.CommitScene("chapter", Completion(), SceneRunOutcome.SceneEnded);
                presentation.OpenAndTakeResume();
                bridge.EnterScene("chapter", State("scene2"));
                presentation.Show("line");

                PlaythroughSaveSnapshot playthrough = save.Capture();
                DialogueLogEntry second = presentation.Backlog.Entries[1];
                DialogueLogEntry current = presentation.Backlog.Entries[2];

                int sceneIndex = playthrough.FindSceneIndexBySerial(second.lineSequence);
                Check(sceneIndex == 0 && playthrough.FindSceneIndexBySerial(current.lineSequence) == -1, "장면 찾기가 틀렸다");

                // ManualSaveFlow.ForkFromBacklogAsync가 하는 일 — 줄 세기는 연출 기억의 몫이다.
                SceneRecord origin = playthrough.Scenes[sceneIndex];
                presentation.Memory.ReadPastUnit(second, origin.Checkpoint.HostSerialStart,
                    out string inherited, out string resumePoint);
                Check(resumePoint != null, "줄 좌표를 만들지 못했다");

                new PlaythroughForkService(store, ContentVersion).ForkFromScene(playthrough, sceneIndex, inherited, resumePoint);

                var driver = new ProgressionDriver();
                var restored = new PresentationRig();
                Launcher(store, driver, restored).Resume();

                Check(driver.LastRestorePath != null && driver.LastRestorePath.Count == 0, "갈라진 회차가 경로 복원으로 열리지 않았다");
                Check(restored.Backlog.Entries.Count == 0 && restored.Backlog.NextLineSequence == 0, "장면 앞 백로그만 물려받아야 한다(여기선 없음)");
                LineTarget resume = restored.OpenAndTakeResume();
                Check(resume?.Occurrence == 2 && resume.LineId == "line", "줄 좌표가 전달되지 않았다");
            }));

            #endregion

            #region 연출 기억의 입구

            await Test("연출 기억: 지금 줄까지 꺼내 되돌리면 다음 단위가 그 줄까지 시크한다", () => Run(() =>
            {
                var before = new PresentationRig();
                before.Show("prev");
                before.OpenAndTakeResume();                       // 단위 경계 — prev는 단위 앞 줄
                before.Show("a");
                before.Show("b");
                before.Show("a");

                before.Stage.IsSeeking = true;
                Check(!before.Memory.TryCaptureResumePoint(out _, out _), "시크 중에 재개 지점을 꺼냈다");
                before.Stage.IsSeeking = false;

                Check(before.Memory.TryCaptureResumePoint(out string resumePoint, out string preview), "재개 지점을 꺼내지 못했다");
                Check(preview == "a 대사", "미리보기가 지금 줄이 아니다");
                string backlog = before.Memory.CaptureBacklogBeforeUnit();
                Check(PresentationMemory.ReadBacklog(before.Memory.CaptureBacklog()).Count == 4, "백로그 전부가 아니다");

                var after = new PresentationRig();
                after.Memory.Restore(backlog, resumePoint);

                Check(after.Backlog.Entries.Single().lineId == "prev", "단위 앞 백로그만 되돌아와야 한다");
                LineTarget resume = after.OpenAndTakeResume();
                Check(resume != null && resume.LineId == "a" && resume.Occurrence == 2, "줄 좌표(두 번째 a)가 아니다");
                Check(after.OpenAndTakeResume() == null, "재개 예약이 두 번째 단위에도 걸렸다");
            }));

            await Test("연출 기억: 하나라도 깨져 있으면 아무것도 바꾸지 않는다", () => Run(() =>
            {
                var presentation = new PresentationRig();
                presentation.Show("kept");

                Throws<InvalidDataException>(() => presentation.Memory.Restore(PresentationMemory.Backlog(Array.Empty<DialogueLogEntry>()), "{garbage"));
                Throws<InvalidDataException>(() => presentation.Memory.Restore("{garbage", null));

                Check(presentation.Backlog.Entries.Single().lineId == "kept", "깨진 기억으로 백로그를 바꿨다");
                Check(presentation.OpenAndTakeResume() == null, "깨진 기억으로 재개를 걸었다");

                presentation.Memory.Restore("", null);
                Check(presentation.Backlog.Entries.Count == 0, "빈 백로그 문자열은 빈 백로그다");
            }));

            await Test("연출 기억: 과거 단위의 줄을 셀 수 없으면 그 단위의 루트에서 시작한다", () => Run(() =>
            {
                var presentation = new PresentationRig();
                presentation.Show("before");
                presentation.Show("line");

                // 단위 시작 순번이 그 줄보다 뒤다 — 기록이 잘려 나간 꼴. 줄 좌표를 만들 수 없다.
                presentation.Memory.ReadPastUnit(presentation.Backlog.Entries[0], 1,
                    out string inherited, out string resumePoint);

                Check(resumePoint == null, "셀 수 없는 줄로 재개 지점을 만들었다");
                Check(PresentationMemory.ReadBacklog(inherited).Single().lineId == "before", "물려받는 백로그가 단위 앞까지가 아니다");
            }));

            #endregion

            Console.WriteLine();
            Console.WriteLine($"{_passed} passed, {Failed.Count} failed.");
            return Failed.Count == 0 ? 0 : 1;
        }
        finally
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }
}
