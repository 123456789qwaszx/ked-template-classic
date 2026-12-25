using System;
using System.Collections.Generic;
using Ked.Progression;

namespace Ked.Samples.UI
{
    // 바깥(Unity 입력 · 재생 · 진행)이 흐름을 부르는 입구. 몸은 각 화면 파일의 private 처리에 있고, 여기는 잇기만 한다.
    public sealed partial class KedUIFlow
    {
        // KedUIHost가 Esc를 읽어 부른다.
        public void OnCancelPressed() => HandleCancel();

        // KedUIHost가 매 프레임 부른다 — 재생 상태에 바뀜을 알리는 이벤트가 없다.
        public void SyncPlaybackState() => RefreshPlaybackState();

        // 시작 · 타이틀 복귀. 재생은 이미 끝나 있어야 한다.
        public bool HomeVisible => _ui.CurrentRoot is TitleScreen && !_ui.HasPanel;
        public void GoToTitle() => HandleGoToTitle();

        // 재생을 끝내고 타이틀로 — 메뉴의 [타이틀로]와 같은 길이다.
        public void ExitToTitle() => ReturnToTitle();

        // 진행 JSON을 다시 읽었을 때 챕터 카드의 바탕(시나리오)을 바꿔 든다. 열려 있는 챕터 카드는 다시 열어야 새 목록이다.
        public void UseStory(ScenarioDefinition story) => _story = story;

        // 메뉴를 닫거나 숨긴 HUD를 다시 열어야 하면 기존 GoTo를 따른다.
        public bool TrySeekPreview(string lineId, long us, Func<string, long, bool> seek) =>
            _launcher != null && !_controls.UiOwnsInput && _launcher.TrySeekPreview(lineId, us, seek);

        // 줄로 가기 · 이야기 고르기(툴의 요청 · 명령줄 — ClassicBootstrap.Request.cs).
        // 열린 화면을 닫고 새 회차나 저장하지 않는 줄 미리 보기를 연다.
        // 재생 화면은 재생이 시작될 때 본체가 연다(GoToPresentationView). 인자의 뜻은 ProgressionLauncher.StartAtAsync.
        public async void GoTo(
            ChapterDefinition chapter,
            string sceneRootEpisodeId,
            IReadOnlyList<ScenePathStep> path,
            string lineId,
            IReadOnlyCollection<string> openEpisodes = null,
            bool previewLine = false,
            long? atUs = null)
        {
            if (_launcher == null)
                return;

            try
            {
                StopFastForward();
                CloseAllPanels();

                await _launcher.StartAtAsync(chapter, sceneRootEpisodeId, path, lineId, openEpisodes, previewLine, atUs);
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogException(error);
            }
        }

        // 세워 보기(툴의 요청 · 명령줄 — ClassicBootstrap.Request.cs). 줄로 가기와 같은 차례로 열되, 저장하지 않는 미리 보기 회차다
        // (ProgressionLauncher.StartPreviewAsync). 챕터는 메모리에서 지은 장면 하나다.
        public async void Preview(ChapterDefinition chapter, bool stand)
        {
            if (_launcher == null)
                return;

            try
            {
                StopFastForward();
                CloseAllPanels();

                await _launcher.StartPreviewAsync(chapter, stand);
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogException(error);
            }
        }

        // IPresentationView — 재생이 시작될 때 본체가 부른다.
        public void GoToPresentationView()
        {
            // 외부 미리보기로 바로 전환해도 타이틀의 확인창과 음악이 남지 않게 한다.
            if (_ui.CurrentRoot is TitleScreen title)
            {
                if (_dialog is ConfirmDialog) CloseDialog();
                title.GetComponent<TitleMusic>().Stop();
            }
            OpenPlay();
        }

        // IChapterEndView — 챕터가 끝까지 갔을 때 SceneRunner가 부른다.
        void IChapterEndView.Show(ChapterDefinition chapter, EpisodeNode lastEpisode, ChapterState state)
            => HandleChapterEnd(chapter, lastEpisode, state);
    }
}
