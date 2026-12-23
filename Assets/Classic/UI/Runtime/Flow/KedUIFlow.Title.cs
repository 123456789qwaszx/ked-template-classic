using System;
using UnityEngine;
using System.Linq;

namespace Ked.Samples.UI
{
    // 01 타이틀 — 작품 표지와 회차 상태에 맞춘 시작 메뉴.
    public sealed partial class KedUIFlow
    {
        // Root를 타이틀로. 열린 Panel은 GoToTitle이 먼저 닫았다.
        private void OpenTitle()
        {
            _ui.SwitchRoot<TitleScreen>(
                Presentation<TitleScreen>(),
                afterPresented: root =>
                {
                    BindView(root, ApplyBindings);
                    RefreshTitle(root);

                    // 스토리 예제의 챕터 끝에서 왔으면 챕터 카드 화면을 다시 연다.
                    if (_reopenStory)
                    {
                        _reopenStory = false;
                        OpenStory();
                    }
                },
                afterClosed: Unbind);
        }

        private void ApplyBindings(TitleScreen root)
        {
            AddBinding(root,
                r => r.StartClicked += HandleStartClicked,
                r => r.StartClicked -= HandleStartClicked);

            AddBinding(root,
                r => r.ContinueClicked += HandleContinueClicked,
                r => r.ContinueClicked -= HandleContinueClicked);

            AddBinding(root,
                r => r.LoadClicked += OpenLoad,
                r => r.LoadClicked -= OpenLoad);

            AddBinding(root,
                r => r.ExtraClicked += OpenExtra,
                r => r.ExtraClicked -= OpenExtra);

            AddBinding(root,
                r => r.SettingsClicked += OpenSettings,
                r => r.SettingsClicked -= OpenSettings);

            AddBinding(root,
                r => r.QuitClicked += HandleQuitClicked,
                r => r.QuitClicked -= HandleQuitClicked);
        }

        #region Handlers

        // 한 챕터 작품도 기존 시작 확인과 회차 생성 절차를 그대로 거친다.
        private void HandleStartClicked()
        {
            if (_launcher == null || _launcher.IsTransitioning || Blocked) return;
            if (_story?.Chapters.Count == 1)
                HandleStoryChapterClicked(0);
            else
                OpenStory();
        }

        private void HandleContinueClicked()
        {
            if (_launcher == null || _launcher.IsTransitioning || Blocked) return;
            if (!HasResumePoint() || _launcher?.Resume() != true)
            {
                RefreshTitle(_ui.GetUI<TitleScreen>());
                _modals.Notice(NoticePanel.Message.LoadFailed);
            }
        }

        private void HandleQuitClicked()
        {
            if (!HomeVisible || _dialog != null || _exiting || _launcher?.IsTransitioning == true) return;
            Ask(T("게임을 종료할까요?", "Quit the game?"),
                T("현재 창을 닫습니다.", "The game window will close."), T("종료", "Quit"), () =>
                {
                    if (!HomeVisible || _exiting || _launcher?.IsTransitioning == true) return;
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });
        }

        #endregion

        #region Refresh

        private void RefreshTitle(TitleScreen root)
        {
            var model = new TitleScreen.Model
            {
                CanContinue = HasResumePoint(),
                ShowLoad = _saves != null,
                ShowExtra = _story?.Chapters.Count > 0,
                WorkTitle = Library?.Title ?? Text(_example?.TitleKey),
                Cover = _example?.Preview
            };
            if (Library != null)
            {
                // 표지가 없는 작품에 본편의 임의 장면을 노출하지 않는다.
                model.Cover = TitleArt("backgrounds/cover.png");
                model.Logo = TitleArt("title/logo.png");
                model.LoadMusic = TitleTheme();
                FillTitleRecords(root, model);
            }
            root.Present(model);
        }

        // 파일 감시에서 표지와 음악을 갱신해도 탐색 중인 버튼과 회차 상태는 유지한다.
        public void RefreshTitleAssets()
        {
            if (_disposed || Library == null || _ui.CurrentRoot is not TitleScreen root) return;
            root.SetAssets(TitleArt("backgrounds/cover.png"), TitleArt("title/logo.png"), TitleTheme());
        }

        private Func<AudioClip> TitleTheme()
        {
            if (ProjectSounds.Files.Contains("audio/title.wav"))
                return () => ProjectSounds.Resolve("audio/title");
            if (_story?.StartChapterId == "summer_frequency_01" && ProjectSounds.Files.Contains("audio/shore.wav"))
                return () => ProjectSounds.Resolve("audio/shore");
            return null;
        }

        private static Sprite TitleArt(string relativePath)
        {
            string file = ProjectPictures.Files.FirstOrDefault(p =>
                p.Equals(relativePath, StringComparison.OrdinalIgnoreCase));
            return file == null ? null : ProjectPictures.ResolveFile(file);
        }

        // 회차가 있거나 목록을 읽지 못하면 새 회차를 만들기 전에 확인한다.
        private bool HasAnyProgress()
        {
            if (Library == null) return HasResumePoint();
            try { return Library.Store.ActiveId != null || Library.Store.ListPlaythroughIds().Count > 0; }
            catch (Exception) { return true; }
        }

        private bool HasResumePoint()
        {
            try
            {
                return _hasResumePoint != null && _hasResumePoint();
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[Ked UI] 이어하기 기록을 확인하지 못했다 — 이어하기를 막는다. {error.Message}");
                return false;
            }
        }

        #endregion
    }
}
