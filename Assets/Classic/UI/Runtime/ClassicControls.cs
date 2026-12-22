using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // Classic 씬의 보조 창과 페이지 내부에서 사용하는 전용 컨트롤.
    [Serializable]
    internal sealed class ClassicControls
    {
        [Serializable]
        public class Dialog
        {
            public GameObject root;
            public TMP_Text title;
        }

        [Serializable]
        public sealed class Confirm : Dialog
        {
            public TMP_Text body;
            public Button back;
            public Button accept;
        }

        [Serializable]
        public sealed class Resolution : Dialog
        {
            public Button[] sizes;
            public Button native;
            public Button close;
        }

        [Serializable]
        public sealed class Picture : Dialog
        {
            public Image art;
            public Button close;
        }

        [Serializable]
        public sealed class Epilogue : Dialog
        {
            public TMP_Text body;
            public TMP_Text credit;
            public Button close;
        }

        [Serializable]
        public sealed class SaveRow
        {
            public GameObject root;
            public TMP_Text summary;
            public TMP_Text damaged;
            public Button rename;
            public Button copy;
            public Button delete;
        }

        [Serializable]
        public sealed class SaveManager : Dialog
        {
            public TMP_Text empty;
            public SaveRow[] rows;
            public Button prev;
            public Button next;
            public Button close;
        }

        [Serializable]
        public sealed class Rename : Dialog
        {
            public TMP_InputField input;
            public Button back;
            public Button accept;
        }

        [Serializable]
        public sealed class VoiceRow
        {
            public GameObject root;
            public TMP_Text speaker;
            public TMP_Text volume;
            public Button minus;
            public Button plus;
            public Button toggle;
            public Button listen;
        }

        [Serializable]
        public sealed class VoiceList : Dialog
        {
            public VoiceRow[] rows;
            public Button prev;
            public Button next;
            public Button close;
        }

        [Serializable]
        public sealed class Tile
        {
            public GameObject root;
            public GameObject unlocked;
            public Image preview;
            public TMP_Text title;
            public TMP_Text number;
            public Button open;
        }

        [Serializable]
        public sealed class Gallery
        {
            public GameObject root;
            public TMP_Text count;
            public Button prev;
            public Button next;
            public Tile[] tiles;
        }

        [Serializable]
        public sealed class Warning
        {
            public GameObject root;
            public TMP_Text message;
        }

        public Confirm question;
        public Confirm retry;
        public Resolution resolution;
        public Picture picture;
        public Epilogue epilogue;
        public SaveManager saves;
        public Rename rename;
        public VoiceList voices;
        public Gallery album;
        public Gallery endings;
        public Warning warning;
        public Button recover;
        public Button manageSave;
        public Button manageLoad;
        public Button audio;
        public Button characters;
        public Button instant;
        public Button skipRead;
        public Button choose;
        public TMP_Text shortcuts;

        public void Initialize()
        {
            foreach (var window in new Dialog[] { question, retry, resolution, picture, epilogue, saves, rename, voices })
            {
                window.root.SetActive(false);
                ((RectTransform)window.root.transform).anchoredPosition = Vector2.zero;
            }
            warning.root.SetActive(false);
            foreach (var button in new[] { recover, manageSave, manageLoad, audio, characters })
                button.gameObject.SetActive(false);
        }
    }
}
