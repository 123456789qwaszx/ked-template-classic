using System;
using System.Linq;
using Ked.Progression;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        public EndingCredits Credits { get; set; }

        // SceneRunner가 본편 저장 성공을 알린 시점이다. 감상 이력을 따로 저장하며
        // 실패해도 대사, 선택, 보상이나 본편 저장을 다시 실행하지 않는다.
        private void HandleChapterEnd(ChapterDefinition chapter, EpisodeNode lastEpisode, ChapterState state)
        {
            if (!_configured || chapter == null || _exiting || !IsPlayRoot || _ui.TopPanel is EpisodeEndPanel)
                return;

            StopFastForward();
            if (_ui.HasPanel) CloseAllPanels();
            if (_playScreen.IsHudHidden) _controls.RestoreHud();

            string id = chapter.ChapterId;
            bool preview = _launcher.IsPreview;
            bool bazaar = Library?.Bazaar == true && id == "dune_bazaar_01";
            bool trusted = state.Stats.TryGetValue("trust", out int trust) && trust > 0;
            string route = bazaar ? id + (trusted ? "/tip" : "/alone") : null;
            PushPanel<EpisodeEndPanel>(panel =>
            {
                BindView(panel, BindEnd);
                Action next = null;
                void Continue() => next?.Invoke();
                AddBinding(panel, p => p.ContinueClicked += Continue, p => p.ContinueClicked -= Continue);

                void Card(string kicker, string title, string body, string action = null, string result = null)
                {
                    panel.Present(new EpisodeEndPanel.Model
                    {
                        Kicker = kicker, Title = title, Body = body, Result = result,
                        Picture = Library == null ? null : TitleArt("backgrounds/cover.png"),
                        ActionLabel = action, ReturnLabel = T("타이틀로", "Title")
                    });
                }

                void StartNext(string nextId)
                {
                    if (_disposed || _exiting || _ui.TopPanel != panel) return;
                    try
                    {
                        // 콜백이 반환되어 드라이버가 멈춘 뒤에만 독립된 다음 회차를 시작한다.
                        if (!_launcher.IsRunning && !_launcher.IsTransitioning && !_launcher.IsPreview &&
                            _story.TryGetChapter(nextId, out _))
                        {
                            CloseAllPanels();
                            _launcher.StartChapter(nextId);
                            return;
                        }
                    }
                    catch (Exception error)
                    {
                        Debug.LogWarning("[진행] 다음 장을 열지 못했습니다. " + error.Message);
                        // 패널을 닫은 다음의 실패는 새 인스턴스에 다시 바인딩한다.
                        if (_ui.TopPanel != panel)
                        {
                            if (IsPlayRoot) HandleChapterEnd(chapter, lastEpisode, state);
                            return;
                        }
                    }
                    Card(T("장 종료", "CHAPTER END"), T("다음 장을 열지 못했습니다", "Could not start the next chapter"),
                        T("마친 장의 기록은 남아 있습니다.", "Your completed chapter is saved."),
                        T("다시 시도", "Retry"));
                }

                void Complete()
                {
                    next = null;
                    if (!preview && Library != null && !Library.TryFinish(id, route))
                    {
                        next = Complete;
                        Card(T("감상 기록", "EXTRAS"), T("완독 기록을 남기지 못했습니다", "Could not save completion"),
                            T("본편은 저장됐습니다. 저장 공간을 확인하고 감상 기록을 다시 저장해 주세요.",
                                "The story is saved. Check free space and retry saving the unlocks."),
                            T("다시 시도", "Retry"));
                        return;
                    }

                    var chapters = _story.Chapters;
                    int index = 0;
                    while (index < chapters.Count && chapters[index].ChapterId != id) index++;
                    bool known = index < chapters.Count;
                    if (!preview && known && index == chapters.Count - 1 && Credits != null)
                    {
                        RollCredits(panel);
                        return;
                    }

                    if (!preview && known && index + 1 < chapters.Count)
                    {
                        string nextId = chapters[index + 1].ChapterId;
                        next = () => StartNext(nextId);
                    }

                    string heading = preview ? T("미리보기", "PREVIEW") :
                        known ? $"CHAPTER    {index + 1:00}" : "CHAPTER";
                    string body = preview ? T("미리보기를 마쳤습니다.", "Preview finished.") :
                        known ? T($"{index + 1}장을 마쳤습니다.", $"Chapter {index + 1} complete.") :
                            lastEpisode?.Title;
                    string result = string.Join("   ·   ", chapter.Stats.Where(s => state.Stats.ContainsKey(s.Key))
                        .Select(s => $"{(string.IsNullOrWhiteSpace(s.DisplayName) ? s.Key : s.DisplayName)}  {state.Stats[s.Key]}"));
                    Card(heading, ChapterName(chapter), bazaar && !preview ? Afterword(trusted) : body,
                        next == null ? null : T("다음 장으로", "Next chapter"), result);
                }
                Complete();
            });
        }

        private void RollCredits(EpisodeEndPanel panel)
        {
            string key = "audio/" + Credits.Music;
            AudioClip music = Credits.Music != null && ProjectSounds.Files.Contains(key + ProjectSounds.SoundExtension)
                ? ProjectSounds.Resolve(key) : null;
            Sprite picture = Credits.Picture == null ? null : TitleArt("backgrounds/" + Credits.Picture + ".png");
            panel.Roll(Credits, picture ?? TitleArt("backgrounds/cover.png"), TitleArt("title/logo.png"),
                Library?.Title ?? ChapterName(_launcher.CurrentChapter), music, English);
        }

        private void BindEnd(EpisodeEndPanel panel)
        {
            // 외부 미리보기로 곧바로 넘어가면 이 패널에서 연 질문도 함께 닫는다.
            Action skipCancel = null;
            AddCleanup(panel, () =>
            {
                if (skipCancel != null && _cancelDialog == skipCancel) CloseDialog();
            });

            void ConfirmSkip()
            {
                if (_dialog != null || _exiting || _ui.TopPanel != panel) return;
                bool alreadyPaused = panel.Paused;
                panel.SetPaused(true);
                Ask(T("크레딧을 건너뛸까요?", "Skip credits?"),
                    T("타이틀로 돌아갑니다. 완독 기록과 열린 감상 자료는 유지됩니다.",
                        "Return to the title. Your completion and unlocks will be kept."),
                    T("건너뛰기", "Skip"), ReturnToTitle, () => panel.SetPaused(alreadyPaused || !Application.isFocused));
                skipCancel = _cancelDialog;
            }
            AddBinding(panel, p => p.TitleClicked += ReturnToTitle, p => p.TitleClicked -= ReturnToTitle);
            AddBinding(panel, p => p.SkipClicked += ConfirmSkip, p => p.SkipClicked -= ConfirmSkip);
        }
    }
}
