using System;
using System.Collections.Generic;
using Ked.Progression.Save;
using UnityEngine;
using UnityEngine.UI;
using Preview = Ked.Samples.UI.SaveManagerDialog.Preview;
using SlotTarget = Ked.Samples.UI.SaveSlotControls.Target;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        internal SaveSlotService SlotService;
        internal ClassicSlotIndex SlotIndex;
        private SaveSlotsPage _slotPage;
        private int _loadSource;
        private bool _fromRecordSettings;
        private Preview _incoming;

        private void RecordSettings()
        {
            if (_slotControls?.Busy == true || _loadingQuick) return;
            ClosePanel();
            _fromRecordSettings = true;
            OpenSettings();
        }

        private void EndSlots(UIBase closed)
        {
            if (closed is not SaveSlotsPage page || _slotPage != page) return;
            page.Manage = null;
            page.Retry = null;
            page.StopHover();
            _slotPage = null;
            _incoming = null;
            _slotControls.Unbind();
        }

        private void PresentSlots(SaveSlotsPage page, bool save)
        {
            _slotPage = page;
            page.English = English;
            page.Manage = _slotControls.OpenManager;
            page.Retry = () => _slotControls.Reload(_slotControls.Current.Number);
            page.ManageSlots.GetComponent<KedButton>().SetLabel(T("관리", "Manage"));
            if (save)
            {
                SetLabel(page, "SaveIntro", T("저장할 번호를 선택하세요.", "Choose a slot for this scene."));
                _incoming = CurrentRecord();
                _slotControls.Present(page, true);
                return;
            }
            _incoming = null;
            var load = (LoadPage)page;
            string[] captions = { T("수동", "Manual"), T("빠른 저장", "Quick"), T("자동 기록", "Auto") };
            for (int i = 0; i < captions.Length; i++)
            {
                int index = i;
                Bind(KedUIUtil.FindChild<Button>(page, "Source" + i), captions[i], () => SelectSource(load, index));
            }
            SelectSource(load, _loadSource);
        }

        private void SelectSource(LoadPage page, int index)
        {
            if (_slotPage != page || _slotControls.Busy || _loadingQuick) return;
            _loadSource = index;
            _slotControls.Unbind();
            page.StopHover();
            string[] areas = { "Manual", "Quick", "Auto" };
            for (int i = 0; i < areas.Length; i++)
            {
                var tab = KedUIUtil.FindChild<KedButton>(page, "Source" + i);
                tab.SetSelectedLook(index == i);
                KedUIUtil.SetActive(KedUIUtil.FindChild<Transform>(page, areas[i]), index == i);
                if (index == i) KedUIUtil.Focus(tab.Button);
            }
            if (index == 0) _slotControls.Present(page, false);
            else PresentSpecial(page, index == 2);
        }

        private void ReadRecordInput()
        {
            if (_slotControls?.Busy == true || _loadingQuick || _slotPage == null) return;
            bool manual = _recordTab == RecordPanel.Tab.Save || _loadSource == 0;
            if (!Input.GetKeyDown(KeyCode.Tab))
            {
                if (manual) _slotPage.ReadInput();
                return;
            }
            _slotPage.StopHover();
            var panel = _ui.GetUI<RecordPanel>();
            var buttons = new List<Button>();
            void Add(Button b)
            {
                if (b != null && b.isActiveAndEnabled && b.IsInteractable()) buttons.Add(b);
            }
            foreach (var key in new[] { "RecordTab_0", "RecordTab_1", "ToSettings", "Back",
                "Source0", "Source1", "Source2", "QuickLoad", "PreviousRun", "RetrySlots" })
                Add(KedUIUtil.FindChild<Button>(panel, key));
            if (manual)
            {
                Add(_slotPage.GridFocus);
                Add(KedUIUtil.FindChild<Button>(_slotPage, "PreviousPage"));
                Add(KedUIUtil.FindChild<Button>(_slotPage, "NextPage"));
                Add(_slotPage.ManageSlots);
            }
            Add(KedUIUtil.FindChild<Button>(panel, "RecordTab_2"));
            Add(KedUIUtil.FindChild<Button>(panel, "RecordTab_3"));
            if (buttons.Count == 0) return;
            int at = buttons.FindIndex(b => b.gameObject == KedUIUtil.CurrentFocus());
            int step = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1;
            KedUIUtil.Focus(buttons[(at + step + buttons.Count) % buttons.Count]);
        }

        private Preview CurrentRecord()
        {
            _launcher.Saves.Memory.TryCaptureResumePoint(out _, out var line);
            return new Preview
            {
                Title = ChapterLabel(), Image = Library?.CurrentSlotArt(), Text = line,
                Meta = DateTime.Now.ToString("yyyy.MM.dd  HH:mm")
            };
        }

        private Preview Describe(SaveSlotEntry row, string number, Sprite art)
        {
            string chapter = !string.IsNullOrEmpty(row.ChapterId) && _story.TryGetChapter(row.ChapterId, out var c)
                ? ChapterName(c) : row.ChapterId;
            string title = string.IsNullOrWhiteSpace(row.Label) || row.Label == row.Preview ? chapter : row.Label;
            if (string.IsNullOrWhiteSpace(title)) title = T("저장 기록", "Saved scene");
            string stamp = DateTimeOffset.TryParse(row.SavedAtUtc, out var time)
                ? time.LocalDateTime.ToString("yyyy.MM.dd  HH:mm") : "—";
            var elapsed = TimeSpan.FromSeconds(Math.Max(0, row.PlaySeconds));
            return new Preview
            {
                Title = string.IsNullOrEmpty(number) ? title : number + "    " + title,
                Meta = $"{chapter}    ·    {stamp}    ·    {(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}",
                Image = art,
                Text = row.Preview
            };
        }

        private void DecorateSlot(SaveSlotCard.Model card, SaveSlotEntry entry)
        {
            if (entry == null && (!card.Selected || _incoming == null)) return;
            var preview = entry == null ? _incoming : Describe(entry, null, Library?.SlotArt(entry.DataKey));
            card.Title = preview.Title;
            card.Image = preview.Image;
            card.Meta = entry == null ? preview.Title + "    ·    " + preview.Meta : preview.Meta;
            card.Line = preview.Text;
        }

        private Preview SlotPreview(SlotTarget target) =>
            Describe(target.Row, target.ReadOnly ? null : target.Number.ToString("00"), Library?.SlotArt(target.Row.DataKey));

        private void ConfirmSlot(SlotTarget target, bool save, Action apply)
        {
            string n = target.Number.ToString("00");
            bool replace = save && target.Row != null;
            string title = !save ? T($"{n}번 기록을 불러올까요?", $"Load slot {n}?")
                : replace ? T($"{n}번 기록을 바꿀까요?", $"Replace slot {n}?")
                : T($"{n}번에 저장할까요?", $"Save in slot {n}?");
            if (target.ReadOnly) title = T("이 기록을 불러올까요?", "Load this save?");
            string caption = !save ? T("불러오기", "Load")
                : replace ? T($"{n}번에 덮어쓰기", $"Overwrite {n}") : T("저장", "Save");
            string note = !save ? T("이 기록에서 새 회차를 시작합니다. 이어하기 대상이 바뀌며 원본 기록은 남습니다.",
                    "Begin a new run from this save. Continue will switch to it. The original save is kept.")
                : replace ? T("기존 기록을 새 장면으로 교체합니다.", "The new scene will replace this save.")
                : T("현재 장면을 빈칸에 저장합니다.", "Save this scene in the empty slot.");
            var memory = _launcher.Saves.Memory;
            var run = _launcher.Saves.Coordinator.PlaythroughId;
            int serial = save ? memory.NextSerial : 0;
            string point = null;
            if (save && (!CanWriteSlot || !memory.TryCaptureResumePoint(out point, out _)))
            {
                _modals.Notice(NoticePanel.Message.SaveFailed);
                return;
            }
            Dialog<SaveManagerDialog>(title, CloseDialog).Confirm(
                target.Row == null ? _incoming : SlotPreview(target), replace ? _incoming : null, note, caption,
                CloseDialog, () =>
                {
                    CloseDialog();
                    if (save && (!CanWriteSlot || run != _launcher.Saves.Coordinator.PlaythroughId ||
                        serial != memory.NextSerial || !memory.TryCaptureResumePoint(out var now, out _) || now != point))
                    {
                        _modals.Notice(NoticePanel.Message.SaveFailed);
                        return;
                    }
                    apply();
                }, replace);
        }

        private void ManageSlot(SlotTarget target)
        {
            string n = target.Number.ToString("00");
            int free = _slotControls.Free;
            var preview = SlotPreview(target);
            string returnButton = null;
            void Back()
            {
                ManageSlot(target);
                if (returnButton != null) KedUIUtil.TryFocus(KedUIUtil.FindChild<Button>(_dialog, returnButton)?.gameObject);
            }
            Action From(string button, Action open) => () =>
            {
                returnButton = button;
                open();
            };
            void Confirm(string title, string message, string caption, Action accept, bool danger = false) =>
                Dialog<SaveManagerDialog>(title, Back).Confirm(preview, null, message, caption, Back, accept, danger);

            void Rename()
            {
                if (target.Locked) return;
                var dialog = Dialog<RenameDialog>(T($"{n}번 이름 변경", $"Rename slot {n}"), Back);
                dialog.Present(target.Row.Label == target.Row.Preview ? "" : target.Row.Label, Back,
                    value => EditSlot(target, () => SlotService.Rename(target.Row.Id, value)));
            }
            void Duplicate() => Confirm(T($"{n}번 기록을 복제할까요?", $"Duplicate slot {n}?"),
                T($"{free:00}번에 사본을 저장합니다. 원본은 유지됩니다.", $"A copy will be saved in slot {free:00}."),
                T("복제", "Duplicate"), () => EditSlot(target, () =>
                {
                    if (!SlotIndex.Reserve(free)) return false;
                    var copy = SlotService.Duplicate(target.Row.Id);
                    if (copy == null) return false;
                    Library?.CopySlotArt(target.Row.DataKey, copy.DataKey);
                    if (!_slotControls.Assign(copy.Id, free))
                        _modals.Notice(NoticePanel.Message.SavedNeedsRefresh);
                    return true;
                }, free));

            string toggle = target.Locked ? T("잠금 해제", "Unlock") : T("잠금", "Lock");
            void ToggleLock() => Confirm(T($"{n}번 기록 {toggle}", $"{toggle} slot {n}"),
                target.Locked ? T("다시 이름을 바꾸거나 덮어쓰고 삭제할 수 있습니다.", "Allow changes to this save.")
                    : T("잠가도 불러오기와 복제는 가능합니다.", "You can still load and duplicate this save."),
                toggle, () => EditSlot(target, () => SlotIndex.SetLocked(target.Row.Id, !target.Locked)));

            void Delete() => Confirm(T($"{n}번 기록을 삭제할까요?", $"Delete slot {n}?"),
                T("삭제하면 이 기록을 되돌릴 수 없습니다.", "This cannot be undone."), T("삭제", "Delete"),
                () => EditSlot(target, () =>
                {
                    if (target.Locked || !SlotService.Delete(target.Row.Id)) return false;
                    Library?.DeleteSlotArt(target.Row.DataKey);
                    return true;
                }), true);

            Dialog<SaveManagerDialog>(T($"{n}번 기록 관리", $"Manage slot {n}"), CloseDialog)
                .Manage(preview, target.Locked, From("Rename", Rename), From("Duplicate", Duplicate),
                    From("ToggleLock", ToggleLock), From("Delete", Delete), CloseDialog);
        }

        private void EditSlot(SlotTarget target, Func<bool> edit, int destination = 0)
        {
            CloseDialog();
            bool ok = false;
            try { ok = _slotControls.CanManage(target, destination) && edit(); }
            catch (Exception error) when (RecordReadError(error)) { Debug.LogWarning("[저장 관리] " + error.Message); }
            _slotControls.Reload(ok && destination > 0 ? destination : target.Number);
            if (!ok) _modals.Notice(NoticePanel.Message.SaveFailed);
        }
    }
}
