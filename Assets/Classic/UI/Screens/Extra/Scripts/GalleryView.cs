using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [Serializable]
    public sealed class GalleryView
    {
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

        public GameObject root;
        public TMP_Text count;
        public Button prev;
        public Button next;
        public Tile[] tiles;
    }
}
