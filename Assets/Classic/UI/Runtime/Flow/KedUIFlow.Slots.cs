using System;
using System.IO;
using System.Linq;
using Ked.Progression.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        internal SaveSlotService SlotService;

        private void PresentSlots(SaveSlotsPage page, bool save)
        {
            _slotControls.Present(page, save);
            var button = save ? Controls.manageSave : Controls.manageLoad;
            button.gameObject.SetActive(false);
            if (SlotService == null) return;
            Bind(button,
                T("저장 관리", "Manage saves"), () => ManageSlots(0));
        }

        private void ManageSlots(int offset)
        {
            var view = Controls.saves;
            int size = view.rows.Length;
            if (!_saves.TryReadSlots(out var slots))
            {
                _modals.Notice(NoticePanel.Message.LoadFailed);
                return;
            }
            var entries = slots.OrderByDescending(e => e.SavedAtUtc, StringComparer.Ordinal).ToList();
            offset = Math.Min(offset, Math.Max(0, entries.Count - 1) / size * size);
            Dialog(view, T("저장 관리", "Manage saves"), CloseDialog);
            view.empty.gameObject.SetActive(entries.Count == 0);
            view.empty.text = T("저장한 장면이 없습니다.", "No saved scenes.");
            foreach (var row in view.rows) row.root.SetActive(false);
            for (int i = offset; i < Math.Min(entries.Count, offset + size); i++)
            {
                var entry = entries[i];
                var row = view.rows[i - offset];
                row.root.SetActive(true);
                bool valid = _saves.CanLoad(entry.Id);
                string date = DateTimeOffset.TryParse(entry.SavedAtUtc, out var stamp)
                    ? stamp.LocalDateTime.ToString("yyyy-MM-dd  HH:mm") : "";
                string label = string.IsNullOrEmpty(entry.Label) ? entry.Preview : entry.Label;
                row.summary.text = $"{i + 1:00}    {date}    {entry.ChapterId}\n{label}";
                row.damaged.gameObject.SetActive(!valid);
                row.rename.gameObject.SetActive(valid);
                row.copy.gameObject.SetActive(valid);
                row.delete.gameObject.SetActive(valid);
                if (!valid)
                {
                    row.damaged.text = T("손상 또는 버전 불일치 · 원본 보존", "Damaged or incompatible · retained");
                    continue;
                }

                void Back() => ManageSlots(offset);
                Bind(row.rename, T("이름 변경", "Rename"),
                    () => RenameSlot(entry, Back));
                Bind(row.copy, T("복제", "Duplicate"),
                    () => EditSlot(entry, () => SlotService.Duplicate(entry.Id) != null));
                Bind(row.delete, T("삭제", "Delete"),
                    () => Ask(T("이 저장을 삭제할까요?", "Delete this save?"),
                        $"{date}    {entry.ChapterId}\n{label}", T("삭제", "Delete"),
                        () => EditSlot(entry, () => SlotService.Delete(entry.Id)), Back));
            }
            PageButtons(view.prev, view.next, offset, size, entries.Count, ManageSlots);
            Bind(view.close, T("닫기", "Close"), CloseDialog).Select();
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
            var view = Controls.rename;
            Dialog(view, T("저장 이름 · 비우면 대사로 복원", "Save name · clear to use dialogue"), back);
            var input = view.input;
            input.text = entry.Label == entry.Preview ? "" : entry.Label;
            void Apply()
            {
                if (_dialog != view.root) return;
                string value = input.text.Trim();
                EditSlot(entry, () => SlotService.Rename(entry.Id, value));
            }
            Bind(view.back, T("취소", "Cancel"), back);
            Bind(view.accept, T("확인", "OK"), Apply);
            input.onSubmit.AddListener(_ => { if (!input.wasCanceled) Apply(); });
            input.Select();
            input.ActivateInputField();
        }
    }
}
