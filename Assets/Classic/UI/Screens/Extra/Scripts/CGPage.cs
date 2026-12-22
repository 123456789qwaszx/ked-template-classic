namespace Ked.Samples.UI
{
    /// <summary>완료한 장의 후일담을 표시한다.</summary>
    [UIViewKey("Ked.CGPage")]
    public sealed class CGPage : UIPage<CGPage.Refs>
    {
        [UnityEngine.SerializeField] private GalleryView gallery;
        public GalleryView Gallery => gallery;

        public enum Refs
        {
            CGInfo,
            CGGrid,
        }
    }
}
