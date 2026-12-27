#if KED_CLASSIC_QA
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ked.Samples.UI
{
    // 별도 검수 빌드에서만 실행한다. 배포용 Player에는 진입점도 저장 폴더 재지정도 없다.
    public sealed partial class KedUIFlow
    {
        internal IEnumerator CaptureClassic(string folder)
        {
            void Require(bool ok, string step)
            {
                if (!ok) throw new InvalidOperationException("Classic QA: " + step);
            }
            IEnumerator Wait(Func<bool> ready, string stage)
            {
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (!ready())
                {
                    Require(Time.realtimeSinceStartupAsDouble < deadline, stage);
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(.45f);
            }
            IEnumerator Shot(string name, Func<bool> ready)
            {
                yield return Wait(ready, name);
                yield return new WaitForEndOfFrame();
                Require(ready(), name);
                var image = ScreenCapture.CaptureScreenshotAsTexture();
                try { File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG()); }
                finally { UnityEngine.Object.Destroy(image); }
                Debug.Log("KED_CLASSIC_SCREEN " + name);
            }
            void ReadNext(bool onlyDisplayed = false)
            {
                if (!_playScreen.TurnPage(1) && (!onlyDisplayed || InLine())) _runtime.AdvanceDispatcher.DispatchAdvance();
            }
            bool InLine() => IsPlayRoot && _runtime.LineFlow.DisplayedLine != null &&
                IsRunning && !_launcher.IsTransitioning && !_ui.HasPanel;
            yield return Shot("title", () => HomeVisible);
            bool summer = _story.StartChapterId == "summer_frequency_01";
            if (summer)
                Require(Library.Title == "여름 주파수" && ClassicLibrary.BackgroundArt("cover") != null &&
                    TitleArt("title/logo.png") != null && Credits?.Music == "reply" && Credits.Picture == "evening",
                    "summer title and credits");
            else Require(Library.Bazaar, "unknown QA project");
            OpenSettings();
            yield return Wait(() => _ui.TopPanel is SettingsPanel, "settings");
            SelectTab(SettingsPanel.Tab.Display);
            yield return Shot("settings", () => _displayPage != null && _displayPage.isActiveAndEnabled);
            ClosePanel();
            yield return Wait(() => HomeVisible, "home");

            for (int route = 0; route < 2; route++)
            {
                OpenStory();
                if (route == 0)
                {
                    yield return Shot("story", () => _ui.TopPanel is StoryPanel);
                    HandleStoryChapterClicked(0);
                    if (summer)
                    {
                        yield return Shot("first", () => InLine() && _runtime.LineFlow.DisplayedLine.Line.Id == "line:sf01_001");
                        Require(ProjectSounds.Resolve("shore") != null, "shore");
                    }
                    // 여름의 004는 누적 서술이다. 대화창이 다시 나타나는 005에서 편집한다.
                    string dialogue = summer ? "line:sf01_005" : "line:db01_005";
                    double until = Time.realtimeSinceStartupAsDouble + 60;
                    while (!InLine() || _runtime.LineFlow.DisplayedLine.Line.Id != dialogue)
                    {
                        Require(Time.realtimeSinceStartupAsDouble < until, "dialogue surface");
                        ReadNext(onlyDisplayed: true);
                        yield return new WaitForSecondsRealtime(.16f);
                    }
                    yield return Shot("dialogue", () => InLine() && _projectDialogue.IsShowing);
                    string line = _runtime.LineFlow.DisplayedLine.Line.Id;
                    // 검수용 저장을 먼저 만들고 같은 대사에서 수정·거절·복구 후 실제 슬롯을 다시 읽는다.
                    yield return Wait(() => _saves.CanSave && InLine(), "ready to save");
                    Require(_saves.TryCreate(), "create slot");
                    Require(_saves.TryReadSlots(out var slots) && slots.Count == 1, "read slot");
                    string slotId = slots[0].Id;
                    string[] before = SlotDigests(folder);
                    yield return CaptureDialogue(Shot, InLine);
                    Require(_runtime.LineFlow.DisplayedLine.Line.Id == line, "unchanged line");
                    Require(before.SequenceEqual(SlotDigests(folder)) && _saves.TryReadSlots(out slots) &&
                        slots.Count == 1 && slots[0].Id == slotId, "unchanged slot");
                    OpenSave();
                    yield return Shot("save", () => _ui.TopPanel is RecordPanel);
                    ClosePanel();
                    yield return Wait(InLine, "close save");
                    OpenLoad();
                    yield return Shot("load", () => _ui.TopPanel is RecordPanel);
                    var load = _saves.LoadAsync(slots[0].Id, CloseAllPanels);
                    yield return Wait(() => load.IsCompleted, "load slot");
                    Require(load.GetAwaiter().GetResult(), "restore slot");
                    yield return Wait(() => InLine() && _runtime.LineFlow.DisplayedLine.Line.Id == line, "restored line");
                    ReturnToTitle();
                    yield return Wait(() => HomeVisible && HasResumePoint(), "saved game on title");
                    HandleContinueClicked();
                    yield return Shot("resumed", () => InLine() && _runtime.LineFlow.DisplayedLine.Line.Id == line);
                    OpenBacklog();
                    yield return Shot("backlog", () => _ui.TopPanel is BacklogPanel);
                    ClosePanel();
                }
                else
                {
                    yield return Wait(() => _ui.TopPanel is StoryPanel, "restart");
                    CloseAllPanels();
                    _launcher.StartChapter(_story.StartChapterId);
                }
                yield return Wait(InLine, "playing");
                double deadline = Time.realtimeSinceStartupAsDouble + 160;
                bool submitted = false;
                var lines = new System.Collections.Generic.List<string>();
                while (!(_ui.TopPanel is EpisodeEndPanel))
                {
                    Require(Time.realtimeSinceStartupAsDouble < deadline, "chapter end");
                    if (summer && InLine())
                    {
                        string id = _runtime.LineFlow.DisplayedLine.Line.Id;
                        if (lines.LastOrDefault() != id) lines.Add(id);
                    }
                    if (_playScreen.Options.IsShowing)
                    {
                        if (!submitted)
                        {
                            var choices = _playScreen.GetComponentsInChildren<CustomOptionItem>()
                                .Where(i => i.IsBound && i.IsInteractable()).ToArray();
                            if (choices.Length == 2)
                            {
                                if (route == 0) yield return Shot("choice", () => _playScreen.Options.IsShowing);
                                choices[route].OnSubmit(new BaseEventData(EventSystem.current));
                                submitted = true;
                            }
                        }
                    }
                    else if (!_ui.HasPanel) ReadNext();
                    yield return new WaitForSecondsRealtime(.16f);
                }
                var save = Library.Store.LoadActive();
                Require(submitted && save.ChapterCompleted, "route " + route);
                if (summer)
                {
                    Debug.Log("KED_SUMMER_ROUTE " + route + " " + string.Join(" ", lines));
                    var expected = new[] { 6 }.Concat(Enumerable.Range(route == 0 ? 7 : 10, 3))
                        .Concat(Enumerable.Range(13, 5)).Select(n => $"line:sf01_{n:000}");
                    Require(lines.SkipWhile(id => id != "line:sf01_006").SequenceEqual(expected),
                        "summer choice, branch and reunion " + route);
                }
                else Require(save.Scenes.Count == 4 && save.Stats["trust"] == 1 - route, "trust " + route);
                yield return Shot(route == 0 ? "ending-a" : "ending-b", () => _ui.TopPanel is EpisodeEndPanel);
                ReturnToTitle();
                yield return Wait(() => HomeVisible && !_exiting, "title after ending");
            }
            Require(summer ? Library.Ended("summer_frequency_01") && Album().Count == 3 && Album().All(Library.Seen)
                : Library.Ended("dune_bazaar_01/tip") && Library.Ended("dune_bazaar_01/alone") &&
                  Album().Any(Library.Seen), "extras unlocked");
            OpenExtra();
            SelectExtraTab(ArchiveKind.Album);
            yield return Shot("album", () => _ui.TopPanel is ExtraPanel);
            SelectExtraTab(ArchiveKind.Epilogue);
            yield return Wait(() => _ui.TopPanel is ExtraPanel, "epilogues");
            if (_dialog == null) OpenArchiveItem(_archive[ArchiveKind.Epilogue].First(e => e.Unlocked));
            yield return Shot("epilogue", () => _dialog != null);
            File.WriteAllText(Path.Combine(folder, "passed.txt"), Library.Title + " · 104/36, reject, repair, reset, unchanged slot, restore, both routes and extras");
            Application.Quit(0);
        }

        private static string Digest(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static string[] SlotDigests(string folder)
        {
            var root = Path.Combine(folder, "saves");
            var files = Directory.GetFiles(Path.Combine(root, "save-slot-data"), "*.json");
            if (files.Length == 0) throw new InvalidDataException("Missing QA slot");
            return files.Append(Path.Combine(root, "save-slots.json")).OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => Path.GetFileName(p) + ":" + Digest(File.ReadAllBytes(p))).ToArray();
        }

        private IEnumerator CaptureDialogue(Func<string, Func<bool>, IEnumerator> shot, Func<bool> inLine)
        {
            var view = _projectDialogue;
            int width = Screen.width, height = Screen.height;
            var ui = Path.Combine(view.DesignRoot, "game", "ui");
            if (Directory.Exists(ui)) throw new InvalidDataException("Expected pristine QA project");
            var png = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath), "dialogue-qa.png"));
            string name = Digest(png) + ".png";
            string image = Path.Combine(ui, "images", name);
            string config = Path.Combine(ui, "overrides.json");
            Directory.CreateDirectory(Path.GetDirectoryName(image));
            void Write(int bottom, int? size)
            {
                var props = new Newtonsoft.Json.Linq.JObject
                {
                    ["image"] = "game/ui/images/" + name, ["bottom"] = bottom
                };
                if (size.HasValue) props["size"] = size.Value;
                var design = new Newtonsoft.Json.Linq.JObject { ["formatVersion"] = 1, ["dialogue"] = props };
                File.WriteAllText(config, design.ToString());
            }

            float defaultSize = view.BoundBox.Line.fontSize;
            float speakerSize = view.BoundBox.Name.fontSize;
            bool Visible() => inLine() && view.IsShowing && view.DialogueSprite != null &&
                view.Accepted.Bottom == 104 && Mathf.Approximately(view.BoundBox.Root.anchoredPosition.y, 58) &&
                Mathf.Approximately(view.BoundBox.Name.fontSize, speakerSize);
            bool Modified() => view.Requested == view.Accepted && Visible() && view.Accepted.Size == 36 &&
                Mathf.Approximately(view.BoundBox.Line.fontSize, 36 * SettingsValues.TextScale);

            File.WriteAllBytes(image, png);
            Write(104, 36);
            Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            yield return shot("dialogue-16x9", () => Modified() && Screen.width == 1600 && Screen.height == 900);
            Screen.SetResolution(2100, 900, FullScreenMode.Windowed);
            yield return shot("dialogue-21x9", () => Modified() && Screen.width == 2100 && Screen.height == 900);

            // 다른 수치도 함께 보낸다. 잘못된 그림이 섞이면 직전 정상 세트 전체를 유지해야 한다.
            var previous = view.Accepted;
            var sprite = view.DialogueSprite;
            File.WriteAllBytes(image, png.Take(png.Length - 12).ToArray());
            Write(64, 32);
            yield return shot("dialogue-rejected", () => view.Requested.Property == "image" &&
                view.Requested.Bottom == 64 && view.Requested.Size == 32 && view.Accepted == previous &&
                view.DialogueSprite == sprite && Visible() && Mathf.Approximately(view.BoundBox.Line.fontSize, 36 * SettingsValues.TextScale));
            // JSON을 다시 쓰지 않아도 같은 경로의 PNG 복구를 감지해야 한다.
            File.WriteAllBytes(image, png);
            yield return shot("dialogue-repaired", () => view.Requested == view.Accepted && view.IsShowing &&
                view.Accepted.Bottom == 64 && view.Accepted.Size == 32 && view.DialogueSprite != null &&
                Mathf.Approximately(view.BoundBox.Root.anchoredPosition.y, 18) &&
                Mathf.Approximately(view.BoundBox.Line.fontSize, 32 * SettingsValues.TextScale));
            Write(104, null);
            yield return shot("dialogue-reset-size", () => view.Requested == view.Accepted && Visible() &&
                view.Accepted.Size == null && Mathf.Approximately(view.BoundBox.Line.fontSize, defaultSize));
            File.Delete(config);
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return shot("dialogue-reset", () => inLine() && view.Requested == view.Accepted && view.IsShowing &&
                view.DialogueSprite == null && view.Accepted.Bottom == null && view.Accepted.Size == null &&
                Mathf.Approximately(view.BoundBox.Line.fontSize, defaultSize) &&
                Mathf.Approximately(view.BoundBox.Root.anchoredPosition.y, 0));
        }
    }
}
#endif
