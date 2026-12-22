#if KED_CLASSIC_QA
using System;
using System.Collections;
using System.IO;
using System.Linq;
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
            bool InLine() => IsPlayRoot && _runtime.LineFlow.DisplayedLine != null &&
                IsRunning && !_launcher.IsTransitioning && !_ui.HasPanel;
            yield return Shot("title", () => HomeVisible);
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
                    // 도입 두 줄은 자막이다. 이름표와 창이 실제로 있는 마루의 첫 대사를 사용한다.
                    double until = Time.realtimeSinceStartupAsDouble + 60;
                    while (!InLine() || _runtime.LineFlow.DisplayedLine.Line.Id != "line:db01_005")
                    {
                        Require(Time.realtimeSinceStartupAsDouble < until, "dialogue surface");
                        if (InLine()) _runtime.AdvanceDispatcher.DispatchAdvance();
                        yield return new WaitForSecondsRealtime(.16f);
                    }
                    yield return Shot("dialogue", () => InLine() && ShowingDialogue);
                    string line = _runtime.LineFlow.DisplayedLine.Line.Id;
                    // 별도 검수 작품의 같은 줄에서 개인 설정과 진행은 그대로 두고 작품 값만 적용·복원한다.
                    int width = Screen.width, height = Screen.height;
                    string config = Path.Combine(_designRoot, "game", "ui", "overrides.json");
                    Require(!File.Exists(config), "clean QA project");
                    Directory.CreateDirectory(Path.GetDirectoryName(config));
                    File.WriteAllText(config, "{\"formatVersion\":1,\"dialogue\":{\"bottom\":76,\"size\":32}}");
                    bool Modified() => InLine() && _accepted?.Bottom == 76 && _accepted.Size == 32 &&
                        ShowingDialogue && Mathf.Approximately(_boundBox.Root.anchoredPosition.y, 30);
                    Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
                    yield return Shot("dialogue-16x9", () => Modified() && Screen.width == 1600 && Screen.height == 900);
                    Screen.SetResolution(2100, 900, FullScreenMode.Windowed);
                    yield return Shot("dialogue-21x9", () => Modified() && Screen.width == 2100 && Screen.height == 900);
                    File.Delete(config);
                    Screen.SetResolution(width, height, FullScreenMode.Windowed);
                    yield return Shot("dialogue-reset", () => InLine() && _requested == _accepted &&
                        _accepted.Bottom == null && _accepted.Size == null && ShowingDialogue &&
                        Mathf.Approximately(_boundBox.Root.anchoredPosition.y, 0));
                    Require(_runtime.LineFlow.DisplayedLine.Line.Id == line, "unchanged line");
                    Require(_saves.TryCreate(), "create slot");
                    Require(_saves.TryReadSlots(out var slots) && slots.Count == 1, "read slot");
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
                    OpenBacklog();
                    yield return Shot("backlog", () => _ui.TopPanel is BacklogPanel);
                    ClosePanel();
                }
                else
                {
                    yield return Wait(() => _ui.TopPanel is StoryPanel, "restart");
                    CloseAllPanels();
                    _launcher.StartChapter(_story.Chapters[0].ChapterId);
                }
                yield return Wait(InLine, "playing");
                double deadline = Time.realtimeSinceStartupAsDouble + 160;
                bool submitted = false;
                while (!(_ui.TopPanel is EpisodeEndPanel))
                {
                    Require(Time.realtimeSinceStartupAsDouble < deadline, "chapter end");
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
                    else if (!_ui.HasPanel) _runtime.AdvanceDispatcher.DispatchAdvance();
                    yield return new WaitForSecondsRealtime(.16f);
                }
                var save = Library.Store.LoadActive();
                Require(submitted && save.ChapterCompleted && save.Scenes.Count == 4 &&
                    save.Stats["trust"] == 1 - route, "route " + route);
                yield return Shot(route == 0 ? "ending-a" : "ending-b", () => _ui.TopPanel is EpisodeEndPanel);
                ReturnToTitle();
                yield return Wait(() => HomeVisible && !_exiting, "title after ending");
            }
            Require(Library.Ended("dune_bazaar_01/tip") && Library.Ended("dune_bazaar_01/alone") &&
                Album().Any(Library.Seen), "extras unlocked");
            OpenExtra();
            yield return Shot("album", () => _ui.TopPanel is ExtraPanel);
            SelectExtraTab(ExtraPanel.Tab.CG);
            yield return Wait(() => _ui.TopPanel is ExtraPanel, "epilogues");
            Epilogue("dune_bazaar_01", ChapterName(_story.StartChapter));
            yield return Shot("epilogue", () => _dialog != null);
            File.WriteAllText(Path.Combine(folder, "passed.txt"), "Classic: save, restore, both endings and extras");
            Application.Quit(0);
        }
    }
}
#endif
