using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Ked.Progression.Save;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        // 타이틀을 그릴 때는 파일을 읽기만 한다. 회차 포인터 변경은 대상 확인 후에만 한다.
        private void FillTitleRecords(TitleScreen root, TitleScreen.Model model)
        {
            var store = Library.Store;
            bool canContinue = model.CanContinue;
            model.CanContinue = model.PreferLoad = model.PreferExtra = false;
            model.Status = "";
            model.Recover = null;
            try
            {
                string activeId = store.ActiveId;
                if (!string.IsNullOrEmpty(activeId))
                {
                    var active = store.LoadPlaythrough(activeId);
                    if (active == null || !MatchesWork(active))
                    {
                        model.Status = active == null
                            ? T("이어하기 기록을 읽을 수 없습니다.", "Cannot read the current run.")
                            : T("현재 작품과 호환되지 않는 기록입니다.", "This run is incompatible with the current story.");
                        model.PreferLoad = model.ShowLoad;
                    }
                    else if (active.ChapterCompleted)
                    {
                        model.PreferExtra = model.ShowExtra &&
                            (_story.Chapters.Any(c => Library.Ended(c.ChapterId)) || Album().Any(Library.Seen));
                    }
                    else if (canContinue)
                        model.CanContinue = true;
                    else
                    {
                        model.Status = T("이어하기 기록을 읽을 수 없습니다.", "Cannot read the current run.");
                        model.PreferLoad = model.ShowLoad;
                    }
                    return;
                }

                var ids = store.ListPlaythroughIds();
                if (ids.Count > 0)
                {
                    // ID는 시간순이 아니다. 현재 작품에서 실제로 재개할 수 있는 최신 회차만 제시한다.
                    PlaythroughSave latest = null;
                    foreach (string id in ids)
                    {
                        try
                        {
                            var save = ResumableRun(id);
                            if (save != null && (latest == null || RunTimestamp(save) > RunTimestamp(latest)))
                                latest = save;
                        }
                        catch (Exception e) when (RecordReadError(e))
                        {
                            Debug.LogWarning("[기록 복구] 읽을 수 없는 회차를 건너뜁니다. " + e.Message);
                        }
                    }
                    if (latest != null)
                    {
                        model.Status = T("이어하기 목록을 복구할 수 있습니다.", "A run is available for recovery.");
                        model.Recover = () => ConfirmTitleRun(root, latest, null);
                    }
                    else
                    {
                        model.Status = T("연결할 회차가 없습니다.", "No compatible run was found.");
                        model.PreferLoad = model.ShowLoad;
                    }
                    return;
                }
                if (model.ShowLoad && _saves != null)
                {
                    if (_saves.TryReadSlots(out var slots)) model.PreferLoad = slots.Count > 0;
                    else
                    {
                        model.Status = T("저장 목록을 읽을 수 없습니다.", "Cannot read the save list.");
                        model.PreferLoad = true;
                    }
                }
            }
            catch (Exception e) when (RecordReadError(e))
            {
                Debug.LogWarning("[타이틀] 기록을 확인하지 못했습니다. " + e.Message);
                model.Status = T("이어하기 기록을 읽을 수 없습니다.", "Cannot read the current run.");
                model.PreferLoad = model.ShowLoad;
            }
        }

        private static bool RecordReadError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is InvalidDataException ||
            e is Newtonsoft.Json.JsonException || e is ArgumentException || e is InvalidOperationException ||
            e is FormatException || e is OverflowException;

        private static DateTime RunTimestamp(PlaythroughSave save) =>
            DateTime.Parse(save.SavedAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

        private bool MatchesWork(PlaythroughSave save) =>
            (string.IsNullOrEmpty(save.ContentVersion) || save.ContentVersion == Library.Version) &&
            _story.TryGetChapter(save.ChapterId, out _);

        private PlaythroughSave ResumableRun(string id)
        {
            var save = Library.Store.LoadPlaythrough(id);
            if (save == null || save.ChapterCompleted || !MatchesWork(save) ||
                !_launcher.CanResumeScene(save.ChapterId, save.CurrentEpisodeId)) return null;
            _launcher.Saves.ValidateRestore(save);
            return save;
        }

        // 정상적인 직전 회차 전환은 타이틀에서 연 불러오기에서만 제공한다.
        private Action PreviousRunAction()
        {
            if (Library == null || _ui.CurrentRoot is not TitleScreen root) return null;
            try
            {
                var current = Library.Store.LoadActive();
                if (current == null || !MatchesWork(current) || (!current.ChapterCompleted && !HasResumePoint()))
                    return null;
                string previous = Library.Store.PreviousId;
                if (string.IsNullOrEmpty(previous) || previous == current.PlaythroughId) return null;
                var target = ResumableRun(previous);
                if (target == null) return null;
                return () => ConfirmTitleRun(root, target, current.PlaythroughId);
            }
            catch (Exception e) when (RecordReadError(e))
            {
                Debug.LogWarning("[불러오기] 직전 회차를 확인하지 못했습니다. " + e.Message);
                return null;
            }
        }

        private void ConfirmTitleRun(TitleScreen root, PlaythroughSave target, string activeId)
        {
            bool previous = activeId != null;
            bool Ready() => !_disposed && !_exiting && _ui.CurrentRoot == root &&
                !_launcher.IsTransitioning && !_launcher.IsRunning &&
                (previous ? _ui.TopPanel is RecordPanel && _recordTab == RecordPanel.Tab.Load : !_ui.HasPanel);
            if (!Ready() || _dialog != null) return;

            string chapter = _story.TryGetChapter(target.ChapterId, out var c) ? ChapterName(c) : target.ChapterId;
            string time = RunTimestamp(target).ToLocalTime().ToString("yyyy-MM-dd  HH:mm");
            string note = T("수동 저장은 유지됩니다. 바로 재생하지 않습니다.",
                "Manual saves will be kept. Playback will not start automatically.");
            Ask(previous ? T("직전 회차로 전환할까요?", "Switch to the previous run?")
                         : T("이어하기 목록을 복구할까요?", "Recover the current run?"),
                $"{chapter}  ·  {time}\n{note}", previous ? T("전환", "Switch") : T("복구", "Recover"), () =>
                {
                    if (!Ready()) return;
                    try
                    {
                        // 확인창을 연 뒤 회차가 바뀌었으면 사용자가 보지 않은 대상으로 전환하지 않는다.
                        var store = Library.Store;
                        string current = store.ActiveId;
                        var checkedRun = ResumableRun(target.PlaythroughId);
                        if ((previous ? current != activeId || store.PreviousId != target.PlaythroughId
                                      : !string.IsNullOrEmpty(current)) ||
                            checkedRun == null || checkedRun.SavedAtUtc != target.SavedAtUtc ||
                            !store.ListPlaythroughIds().Contains(target.PlaythroughId))
                            throw new InvalidDataException("선택한 회차가 변경되었습니다.");
                        store.SetActive(target.PlaythroughId);
                    }
                    catch (Exception e) when (RecordReadError(e))
                    {
                        Debug.LogWarning("[기록 복구] " + e.Message);
                        _modals.Notice(NoticePanel.Message.LoadFailed);
                        return;
                    }
                    if (previous) CloseAllPanels();
                    RefreshTitle(root);
                });
        }
    }
}
