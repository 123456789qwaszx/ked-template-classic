using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class SaveManagerDialog : ClassicDialog
    {
        public sealed class Preview
        {
            public Sprite Image;
            public string Title, Meta, Text;
        }

        [Serializable]
        private sealed class RecordView
        {
            public Image image;
            public TMP_Text fallback;
            public TMP_Text name;
            public TMP_Text meta;
            public TMP_Text text;

            public void Show(Preview value, string unavailable)
            {
                image.sprite = value.Image;
                image.gameObject.SetActive(value.Image != null);
                fallback.gameObject.SetActive(value.Image == null);
                fallback.text = unavailable;
                name.text = value.Title ?? string.Empty;
                meta.text = value.Meta ?? string.Empty;
                text.text = value.Text ?? string.Empty;
            }
        }

        [Header("Management")]
        [SerializeField] private GameObject management;
        [SerializeField] private RecordView managed;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private Button renameButton;
        [SerializeField] private Button duplicateButton;
        [SerializeField] private Button lockButton;
        [SerializeField] private Image lockIcon;
        [SerializeField] private Sprite lockSprite;
        [SerializeField] private Sprite unlockSprite;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button closeButton;

        [Header("Confirmation")]
        [SerializeField] private GameObject confirmation;
        [SerializeField] private TMP_Text prompt;
        [SerializeField] private GameObject single;
        [SerializeField] private RecordView selected;
        [SerializeField] private GameObject compare;
        [SerializeField] private TMP_Text existingLabel;
        [SerializeField] private RecordView existing;
        [SerializeField] private TMP_Text replacementLabel;
        [SerializeField] private RecordView incoming;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button acceptButton;
        [SerializeField] private Button dangerButton;

        private void Display(RecordView view, Preview record)
        {
            view.Show(record, T("미리보기 없음", "No preview available"));
            OnClose(() => view.image.sprite = null);
        }

        internal void Manage(Preview record, bool locked, Action rename, Action duplicate,
            Action toggleLock, Action delete, Action close)
        {
            confirmation.SetActive(false);
            management.SetActive(true);
            Display(managed, record);
            hint.text = locked
                ? T("잠긴 기록입니다. 복제하거나 잠금을 해제할 수 있습니다.", "This save is locked. You can duplicate it or unlock it.")
                : T("기록을 잠그면 이름 변경과 덮어쓰기, 삭제를 막을 수 있습니다.", "Lock this save to prevent renaming, overwriting or deleting it.");
            lockIcon.sprite = locked ? unlockSprite : lockSprite;
            KedUIUtil.SetButton(renameButton, true, !locked);
            KedUIUtil.SetButton(deleteButton, true, !locked);
            Bind(renameButton, T("이름 변경", "Rename"), () => { if (!locked) rename(); });
            Bind(deleteButton, T("삭제", "Delete"), () => { if (!locked) delete(); });
            Bind(duplicateButton, T("복제", "Duplicate"), () => duplicate());
            Bind(lockButton, locked ? T("잠금 해제", "Unlock") : T("잠금", "Lock"), () => toggleLock());
            BindClose(closeButton, close);
        }

        internal void Confirm(Preview record, Preview replacement, string message, string caption,
            Action cancel, Action accept, bool danger = false)
        {
            management.SetActive(false);
            confirmation.SetActive(true);
            prompt.text = message;
            single.SetActive(replacement == null);
            compare.SetActive(replacement != null);
            if (replacement == null)
            {
                Display(selected, record);
            }
            else
            {
                existingLabel.text = T("기존 기록", "Existing save");
                replacementLabel.text = T("새로 남길 장면", "New scene");
                Display(existing, record);
                Display(incoming, replacement);
            }

            acceptButton.gameObject.SetActive(!danger);
            dangerButton.gameObject.SetActive(danger);
            Bind(danger ? dangerButton : acceptButton, caption, () => accept());
            Bind(cancelButton, T("취소", "Cancel"), () => cancel());
            cancelButton.Select();
        }
    }
}
