using System.Collections.Generic;
using Ked.Progression;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private void OpenEnd(ChapterDefinition chapter, EpisodeNode lastEpisode, ChapterState state)
        {
            StopFastForward();
            bool trusted = state.Stats.TryGetValue("trust", out int value) && value > 0;
            if (Library != null && !_launcher.IsPreview)
            {
                Library.Finish(chapter.ChapterId);
                if (Library.Bazaar && chapter.ChapterId == "dune_bazaar_01")
                    Library.Finish(chapter.ChapterId + (trusted ? "/tip" : "/alone"));
            }

            if (_ui.HasPanel)
                CloseAllPanels();

            if (_playScreen.IsHudHidden)
                _controls.RestoreHud();

            PushPanel<EpisodeEndPanel>(panel =>
            {
                BindView(panel, ApplyBindings);
                RefreshEnd(panel, chapter, lastEpisode, state);
                if (Library?.Bazaar == true && chapter.ChapterId == "dune_bazaar_01")
                {
                    SetLabel(panel, "EndBody", Afterword(trusted));
                    SetLabel(panel, "EndKicker", T("모래 시장   ·   1편 끝", "DUNE BAZAAR   ·   END"));
                    SetLabel(panel, "EndResult", T("신뢰도", "Trust") + "  " + value);
                }
            });
        }

        private void ApplyBindings(EpisodeEndPanel panel)
        {
            void Finish() { if (IsFinalChapter) ReturnToTitle(); else ReturnToStory(); }
            AddBinding(panel,
                p => p.TitleClicked += Finish,
                p => p.TitleClicked -= Finish);
        }

        private bool IsFinalChapter => _story != null && _story.Chapters.Count > 0 &&
            _launcher.CurrentChapter == _story.Chapters[_story.Chapters.Count - 1];

        #region Handlers

        // 챕터가 끝까지 갔다(SceneRunner → IChapterEndView). 끝은 재생 화면에서만 온다 —
        // 타이틀로 나가는 중이거나 이미 타이틀이면 띄울 자리가 없다.
        private void HandleChapterEnd(ChapterDefinition chapter, EpisodeNode lastEpisode, ChapterState state)
        {
            if (!_configured || chapter == null)
                return;

            if (_exiting || !IsPlayRoot)
            {
                UnityEngine.Debug.Log("[Ked UI] 재생 화면이 아니라 끝 카드를 띄우지 않는다.");
                return;
            }

            OpenEnd(chapter, lastEpisode, state);
        }

        #endregion

        #region Refresh

        private void RefreshEnd(
            EpisodeEndPanel panel, 
            ChapterDefinition chapter, 
            EpisodeNode lastEpisode, 
            ChapterState state)
        {
            panel.Present(new EpisodeEndPanel.Model
            {
                Title = string.IsNullOrWhiteSpace(chapter.DisplayName) 
                    ? chapter.ChapterId 
                    : chapter.DisplayName,
                LastEpisode = lastEpisode?.Title,
                Stats = EndStats(chapter, state),
                ReturnLabel = IsFinalChapter ? T("타이틀로", "Title") : Text("story.end.return"),
            });
        }

        private static List<EpisodeEndPanel.Stat> EndStats(
            ChapterDefinition chapter, 
            ChapterState state)
        {
            List<EpisodeEndPanel.Stat> stats = new();

            foreach (StatDefinition stat in chapter.Stats)
            {
                if (state.Stats.TryGetValue(stat.Key, out int value))
                    stats.Add(
                        new EpisodeEndPanel.Stat(
                            string.IsNullOrWhiteSpace(stat.DisplayName) 
                                ? stat.Key
                                : stat.DisplayName,
                            value));
            }

            return stats;
        }

        #endregion
    }
}
