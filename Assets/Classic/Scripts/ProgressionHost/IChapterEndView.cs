using Ked.Progression;

// Classic의 종료 화면. 부트스트랩이 마지막 장면 확정 알림에 연결한다.
public interface IChapterEndView
{
    void Show(ChapterDefinition chapter, EpisodeNode lastEpisode, ChapterState state);
}
