using System;
using UnityEngine;
using System.IO;
using System.Linq;
using Ked.Progression.Save;
using TMPro;

namespace Ked.Samples.UI
{
    // 01 타이틀 — 회차 입구(ProgressionLauncher)와 예제 카드.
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

        // 챕터가 여럿이다 — 바로 시작하지 않고 챕터 카드 화면을 연다.
        private void HandleStartClicked()
        {
            OpenStory();
        }

        private void HandleContinueClicked()
        {
            if (!HasResumePoint() || _launcher?.Resume() != true)
            {
                RefreshTitle(_ui.GetUI<TitleScreen>());
                _modals.Notice(NoticePanel.Message.LoadFailed);
            }
        }

        private static void HandleQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        #endregion

        #region Refresh

        private void RefreshTitle(TitleScreen root)
        {
            bool canContinue = HasResumePoint();
            root.Present(new TitleScreen.Model
            {
                Example = _example,
                CanContinue = canContinue,
                ShowLoad = _saves != null,
            });
            if (Library != null) PresentWork(root, canContinue);
        }

        // 이어할 기록이 있는가 — 가벼운 확인이다. 읽다 실패하면 이어하기를 막는다.
        private bool HasAnyProgress()
        {
            if (Library == null) return HasResumePoint();
            try { return Library.Store.ActiveId != null || Library.Store.ListPlaythroughIds().Count > 0; }
            catch (Exception) { return true; }
        }

        private void PresentWork(TitleScreen root, bool playable)
        {
            bool bazaar = Library.Bazaar;
            var store = Library.Store;
            PlaythroughSave active = null;
            string previous = null;
            bool missing = false;
            try
            {
                active = store.LoadActive();
                previous = store.PreviousId;
                missing = active == null && (store.ActiveId != null || store.ListPlaythroughIds().Count > 0);
            }
            catch (Exception) { missing = true; }

            string status = T("새 이야기를 시작하세요", "Start a new story");
            if (active != null && !string.IsNullOrEmpty(active.ContentVersion) && active.ContentVersion != Library.Version)
                status = T("다른 버전의 기록 · 원본을 보존했습니다", "Incompatible version · original retained");
            else if (active?.ChapterCompleted == true)
                status = T("완료한 이야기 · 감상에서 다시 만나세요", "Completed · visit Extras");
            else if (playable && active != null)
            {
                string chapter = _story.TryGetChapter(active.ChapterId, out var c) ? ChapterName(c) : active.ChapterId;
                status = chapter + "   ·   " + TimeSpan.FromSeconds(active.PlaySeconds).ToString(@"hh\:mm\:ss");
            }
            else if (missing || active != null)
                status = T("이어하기 복구 필요 · 수동 저장도 확인하세요", "Recovery needed · check manual saves");

            TMP_Text brand = KedUIUtil.FindChild<TMP_Text>(root, "Brand");
            if (brand != null)
            {
                brand.characterSpacing = 0;
                brand.enableAutoSizing = true;
                brand.fontSizeMax = 80;
                brand.fontSizeMin = 26;
            }
            SetLabel(root, "Brand", Library.Title);
            SetLabel(root, "BrandSubtitle", bazaar ? "DUNE BAZAAR" : "VISUAL NOVEL");
            SetLabel(root, "Tagline", bazaar ? T("모래바람이 멎기 전에", "Before the sand settles") : ChapterName(_story.StartChapter));
            SetLabel(root, "CurrentExample", status);
            SetLabel(root, "BuildLabel", "CLASSIC    /    " + Application.version);
            SetLabel(root, "PreviewTitle", playable && active != null && _story.TryGetChapter(active.ChapterId, out var last)
                ? ChapterName(last) : ChapterName(_story.StartChapter));
            string caption = bazaar ? T("은화 스무 닢, 그리고 하나 남은 길목", "Twenty silver coins and one last passage") : Library.Title;
            if (playable && active?.PendingLoad != null &&
                ProgressionSaveBridge.TryGetLineId(active.PendingLoad, out string id) && Library.Scripts.TryFindLine(id, out var line))
                caption = line.Body;
            SetLabel(root, "PreviewSub", caption);
            var image = KedUIUtil.FindChild<UnityEngine.UI.Image>(root, "PreviewScene");
            if (image != null)
            {
                string file = ProjectPictures.Files.Where(p => p.StartsWith("backgrounds/", StringComparison.Ordinal))
                    .OrderBy(p => p.EndsWith("/cover.png") ? 0 : bazaar && p.EndsWith("/bazaar_street_day.png") ? 1 : 2)
                    .ThenBy(p => p, StringComparer.Ordinal).FirstOrDefault();
                image.sprite = file == null ? null : ProjectPictures.ResolveFile(file);
                if (image.sprite != null) image.color = Color.white;
            }

            var frame = KedUIUtil.FindChild<RectTransform>(root, "Frame");
            if (frame == null) return;
            Clear(frame, "Recovery");
            if (!missing && string.IsNullOrEmpty(previous)) return;
            var button = ActionButton(frame, new Rect(700, 682, 330, 48),
                missing ? T("목록 복구", "Recover index") : T("직전 회차 복원", "Restore previous run"),
                () => Ask(T("기록 복구", "Recovery"), T("이어하기 기록을 전환할까요? 수동 저장은 유지됩니다.",
                    "Switch the current run? Manual saves will be kept."), T("복원", "Restore"), () =>
                {
                    try
                    {
                        if (missing)
                        {
                            if (!store.TryRecoverActive()) throw new InvalidDataException();
                        }
                        else
                        {
                            var prior = store.LoadPlaythrough(previous);
                            if (prior == null || (!string.IsNullOrEmpty(prior.ContentVersion) && prior.ContentVersion != Library.Version))
                                throw new InvalidDataException();
                            _launcher.Saves.ValidateRestore(prior);
                            store.SetActive(previous);
                        }
                        RefreshTitle(root);
                    }
                    catch (Exception) { _modals.Notice(NoticePanel.Message.LoadFailed); }
                }));
            button.name = "Recovery";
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
