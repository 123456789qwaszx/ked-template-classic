# 여름 주파수 · 등대 방송실

첫 생방송을 앞두고 꺼 둔 마이크 너머로 내가 쓴 첫 문장이 들린다. 다음 문장은 아직 쓰지 않았다.

## 실행

Classic 씬에서 **Play → 처음부터**를 누른다. 기본 Project Folder는 `summer-project`다. 기존 플레이어로 열 때는 실행 파일에 `--project`와 이 폴더의 절대 경로를 전달한다. 기존 `sample-project`와 저장 기록을 공유하지 않는다.

## 장면 확인

원고는 17줄이고 한 경로로 읽으면 14줄이다. 6번째 줄에서 두 선택이 갈라지고 13번째 줄에서 다시 만난다.

| 대사 ID | 확인할 내용 |
|---|---|
| sf01_001 | 서하가 창가 라디오를 바라본다. 파도와 피아노가 시작된다. |
| sf01_002~004 | 서술 세 줄이 한 페이지에 쌓인다. 주파수 잡음 뒤에 라디오 쪽으로 화면이 이동한다. |
| sf01_005~006 | 대화창으로 돌아온다. 두 선택에서 각각 다음 에피소드를 확인한다. |
| sf01_007~009 | 아직 쓰지 않았다고 말하면 서하가 빈 원고에 귀를 기울인다. |
| sf01_010~012 | 볼륨을 올리면 라디오가 다시 잡힌다. |
| sf01_013~017 | 라디오가 말을 마친다. 마이크 스위치 소리와 함께 내가 서하를 부르고, 서하가 웃으며 답한다. |

선택 전에 수동 저장하고, 불러온 뒤 다른 답을 고른다. 대화 기록에서 앞 장면으로 돌아갈 때 라디오 구도와 서술 페이지가 맞는지도 확인한다.

## 작품 수정

- **대사와 분기**는 Story Director에서 [summer_frequency.vnproject.json](stories/summer_frequency/summer_frequency.vnproject.json)을 열어 수정한다. 대사를 다듬을 때 기존 대사 ID를 유지한다.
- **연출과 표시 형식**은 Story Tools에서 [연출 대본](stories/summer_frequency/staging/summer_frequency_01_booth.yarn)을 연다. 2번째 줄의 `#nvlpage`는 새 페이지를 시작하고 2~4번째 줄의 `#stack`은 문장을 누적한다.
- **합성**은 Director에서 내보낸 뒤 Story Tools에서 실행한다. CLI를 쓸 때는 이 폴더에서 `st compose stories/summer_frequency/staging --dry-run`으로 변경을 살핀 다음 `--dry-run`을 빼고 실행한다. `exported`와 `game/story`는 도구가 갱신한다.
- **그림**은 `assets/backgrounds`에 있다. 표지는 `cover.png`, 첫 장면은 `booth_listen.png`, 마지막 대사는 `booth.png`다. 이 예제는 인물과 배경이 함께 그려진 두 장의 일러스트를 전환한다. 방송실 그림을 다른 크기로 교체하면 첫 줄의 `bg_scale`과 라디오 구도를 함께 확인한다.
- **타이틀 로고**는 `assets/title/logo.png`다. 다른 작품을 만들 때에는 로고를 교체하거나 이 파일을 빼서 작품명을 표시한다. **타이틀 음악**은 버튼을 누르면 `assets/audio/shore.wav`를 재생한다. 별도 곡을 쓰려면 `assets/audio/title.wav`를 둔다.
- **소리**는 `assets/audio`의 WAV 세 개를 사용한다. `python art-src/make_sounds.py`를 실행하면 세 파일을 합성해 다시 쓴다. 직접 교체한 소리가 있으면 실행 전에 따로 보관한다. 녹음 대사는 포함하지 않는다.

표지와 방송실은 Classic의 여름 주파수 시안에서 가져온 AI 생성 일러스트다. 첫 컷은 같은 방송실 그림을 바탕으로 서하의 시선과 표정을 다시 제작했다. 소리는 Python 표준 라이브러리로 합성했다.
