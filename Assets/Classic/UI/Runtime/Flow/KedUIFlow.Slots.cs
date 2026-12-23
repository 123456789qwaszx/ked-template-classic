using System;
using System.IO;
using System.Linq;
using Ked.Progression.Save;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        internal SaveSlotService SlotService;

        private void PresentSlots(SaveSlotsPage page, bool save)
        {
            _slotControls.Present(page, save);
            if (!save && page is LoadPage load)
            {
                var previous = PreviousRunAction();
                if (previous == null) load.PreviousRun.gameObject.SetActive(false);
                else Bind(load.PreviousRun, T("직전 회차 복원", "Restore previous run"), previous);
            }
            var button = page.ManageSlots;
            button.gameObject.SetActive(false);
            if (SlotService == null) return;
            Bind(button,
                T("저장 관리", "Manage saves"), () => ManageSlots(0));
        }

        private void ManageSlots(int offset)
        {
            if (!_saves.TryReadSlots(out var slots))
            {
                if (_dialog is SaveManagerDialog or RenameDialog) CloseDialog();
                _modals.Notice(NoticePanel.Message.LoadFailed);
                return;
            }
            var entries = slots.OrderByDescending(e => e.SavedAtUtc, StringComparer.Ordinal).ToList();
            var view = Dialog<SaveManagerDialog>(T("저장 관리", "Manage saves"), CloseDialog);
            int size = view.PageSize;
            offset = Math.Min(offset, Math.Max(0, entries.Count - 1) / size * size);
            view.Present(offset, entries.Count, ManageSlots, CloseDialog);
            for (int i = offset; i < Math.Min(entries.Count, offset + size); i++)
            {
                var entry = entries[i];
                bool valid = _saves.CanLoad(entry.Id);
                string date = DateTimeOffset.TryParse(entry.SavedAtUtc, out var stamp)
                    ? stamp.LocalDateTime.ToString("yyyy-MM-dd  HH:mm") : "";
                string label = string.IsNullOrEmpty(entry.Label) ? entry.Preview : entry.Label;
                string summary = $"{date}    {entry.ChapterId}\n{label}";
                void Back() => ManageSlots(offset);
                view.SetRow(i - offset, i + 1, summary, valid,
                    () => RenameSlot(entry, Back),
                    () => EditSlot(entry, () => SlotService.Duplicate(entry.Id) != null),
                    () => Ask(T("이 저장을 삭제할까요?", "Delete this save?"), summary, T("삭제", "Delete"),
                        () => EditSlot(entry, () => SlotService.Delete(entry.Id)), Back));
            }
        }

        private void EditSlot(SaveSlotEntry entry, Func<bool> edit)
        {
            CloseDialog();
            bool ok = false;
            try
            {
                ok = SlotService.Find(entry.Id)?.DataKey == entry.DataKey && _saves.CanLoad(entry.Id) && edit();
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException ||
                e is UnauthorizedAccessException || e is Newtonsoft.Json.JsonException || e is InvalidOperationException)
            {
                Debug.LogWarning("[저장 관리] " + e.Message);
            }
            ShowRecordPage();
            if (!ok) _modals.Notice(NoticePanel.Message.SaveFailed);
        }

        private void RenameSlot(SaveSlotEntry entry, Action back)
        {
            var view = Dialog<RenameDialog>(T("저장 이름 · 비우면 대사로 복원", "Save name · clear to use dialogue"), back);
            view.Present(entry.Label == entry.Preview ? "" : entry.Label, back,
                value => EditSlot(entry, () => SlotService.Rename(entry.Id, value)));
        }
    }
}
