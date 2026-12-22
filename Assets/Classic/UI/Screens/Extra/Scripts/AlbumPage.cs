namespace Ked.Samples.UI
{
    /// <summary>열람 가능한 장소를 표시한다.</summary>
    [UIViewKey("Ked.AlbumPage")]
    public sealed class AlbumPage : UIPage<AlbumPage.Refs>
    {
        [UnityEngine.SerializeField] private GalleryView gallery;
        public GalleryView Gallery => gallery;

        public enum Refs
        {
            AlbumInfo,
            AlbumGrid,
        }
    }
}
