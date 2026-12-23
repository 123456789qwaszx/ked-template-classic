using System;

namespace Ked.Samples.UI
{
    public enum ArchiveKind { Album, Scenes, Music, Notes, Epilogue }

    // 화면에 전달하는 읽기 전용 표본. 잠긴 항목에는 식별자와 종류만 남긴다.
    public sealed class ArchiveEntry
    {
        public ArchiveKind Kind;
        public string Id = "";
        public string Title = "";
        public string Subtitle = "";
        public string Picture = "";
        public float FocusX = .5f, FocusY = .5f, Zoom = 1f;
        public string[] Pages = Array.Empty<string>();
        public string[] Speakers = Array.Empty<string>();
        public bool Unlocked;
    }
}
