# Samples — 예제 게임

연출 런타임(`Ked.Presentation`)과 진행(`Ked.Progression`)을 꽂아 실제로 돌리는 예제다.
라이브러리가 아니라 게임 하나라서, 폴더를 **게임에서 맡은 역할**로 나눈다.

## 돌려 보기

`Scenes/PresentationSample.unity`를 열고 재생한다.

기본 씬은 프로젝트 루트의 `sample-project`를 읽는다. 패키지와 실행 방법은 [Classic 안내](../../README.md)에 있다.

## 폴더 지도

| 폴더 | 무엇 |
|---|---|
| `Scenes/` | 실행 입구 — 씬 하나 |
| `Scripts/` | 예제 코드(기본 어셈블리). `Bootstrap/` 조립 · `ProgressionHost/` 진행 코어를 연출에 꽂는 어댑터(장면 실행 · 로딩 · 저장 브리지) · `Stage/` 무대가 서는 자리(`PresentationUIRoot`)와 디버그 오버레이 |
| `../KedUI/` | Classic 화면 프리팹과 Presentation, 동적 글꼴. 원본은 `com.ked.novel-ui` 패키지에 있다. |
| `UI/App/` | 화면 흐름과 바인딩, 캔버스 — 호스트를 직접 받아야 해서 기본 어셈블리에 있다 |
| `Content/` | 작가가 만드는 것 — `Portraits/` 초상화 원화 · `Motions/` 모션 저작 원본(→ `Assets/Dialogue/motions.json`) · `Resources/` 키로 읽는 배경 · 음원 · `Art/` 이모지 |
| `Settings/` | 씬이 꽂는 설정 에셋 — 대사창 배치 · 화자 정책 · 초상 DB와 빌드 설정 · 오디오 믹서 |

연출 커맨드의 프리셋과 튜닝 기본값은 예제가 아니라 프레임워크 쪽(`Ked.Presentation/Stage/Presets/`)에 있다.
