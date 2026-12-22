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
            Clear(page.transform, "ManageSlots");
            if (SlotService == null) return;
            var button = ActionButton(page.transform, new Rect(1110, 592, 322, 52),
                T("저장 관리", "Manage saves"), () => ManageSlots(0));
            button.name = "ManageSlots";
        }

        private void ManageSlots(int offset)
        {
            const int size = 5;
            if (!_saves.TryReadSlots(out var slots))
            {
                _modals.Notice(NoticePanel.Message.LoadFailed);
                return;
            }
            var entries = slots.OrderByDescending(e => e.SavedAtUtc, StringComparer.Ordinal).ToList();
            offset = Math.Min(offset, Math.Max(0, entries.Count - 1) / size * size);
            var card = Dialog(T("저장 관리", "Manage saves"), 1112, 644, CloseDialog);
            if (entries.Count == 0)
                Label(card, new Rect(40, 120, 980, 80), T("저장한 장면이 없습니다.", "No saved scenes."), 22, Ink);
            for (int i = offset; i < Math.Min(entries.Count, offset + size); i++)
            {
                var entry = entries[i];
                int y = 86 + (i - offset) * 90;
                bool valid = _saves.CanLoad(entry.Id);
                string date = DateTimeOffset.TryParse(entry.SavedAtUtc, out var stamp)
                    ? stamp.LocalDateTime.ToString("yyyy-MM-dd  HH:mm") : "";
                string label = string.IsNullOrEmpty(entry.Label) ? entry.Preview : entry.Label;
                Label(card, new Rect(40, y, 540, 78), $"{i + 1:00}    {date}    {entry.ChapterId}\n{label}", 20, Ink);
                if (!valid)
                {
                    Label(card, new Rect(605, y, 460, 74),
                        T("손상 또는 버전 불일치 · 원본 보존", "Damaged or incompatible · retained"), 19, Ink);
                    continue;
                }

                void Back() => ManageSlots(offset);
                ActionButton(card, new Rect(605, y + 12, 150, 54), T("이름 변경", "Rename"),
                    () => RenameSlot(entry, Back));
                ActionButton(card, new Rect(766, y + 12, 146, 54), T("복제", "Duplicate"),
                    () => EditSlot(entry, () => SlotService.Duplicate(entry.Id) != null));
                ActionButton(card, new Rect(923, y + 12, 146, 54), T("삭제", "Delete"),
                    () => Ask(T("이 저장을 삭제할까요?", "Delete this save?"),
                        $"{date}    {entry.ChapterId}\n{label}", T("삭제", "Delete"),
                        () => EditSlot(entry, () => SlotService.Delete(entry.Id)), Back));
            }
            if (offset > 0) ActionButton(card, new Rect(40, 554, 160, 54), T("이전", "Previous"), () => ManageSlots(offset - size));
            if (offset + size < entries.Count)
                ActionButton(card, new Rect(210, 554, 160, 54), T("다음", "Next"), () => ManageSlots(offset + size));
            ActionButton(card, new Rect(866, 554, 204, 54), T("닫기", "Close"), CloseDialog).Select();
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
            var card = Dialog(T("저장 이름 · 비우면 대사로 복원", "Save name · clear to use dialogue"), 750, 300, back);
            var field = Box(card, "Name", new Rect(32, 96, 686, 66));
            var bg = field.gameObject.AddComponent<Image>();
            var viewport = Box(field, "Viewport", new Rect(14, 0, 658, 66));
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = Label(viewport, new Rect(0, 0, 658, 66), "", 22, Ink);
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = viewport;
            input.textComponent = text;
            input.richText = false;
            input.characterLimit = 36;
            input.text = entry.Label == entry.Preview ? "" : entry.Label;
            void Apply() => EditSlot(entry, () => SlotService.Rename(entry.Id, input.text.Trim()));
            ActionButton(card, new Rect(32, 206, 288, 54), T("취소", "Cancel"), back);
            ActionButton(card, new Rect(430, 206, 288, 54), T("확인", "OK"), Apply);
            input.onSubmit.AddListener(_ => { if (!input.wasCanceled) Apply(); });
            input.Select();
            input.ActivateInputField();
        }
    }
}
