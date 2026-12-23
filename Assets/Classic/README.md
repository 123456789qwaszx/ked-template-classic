# Classic

`Scenes/Classic.unity`에서 무대와 화면을 함께 편집한다. 에디터의 기본 작품은 [여름 주파수](../../summer-project/README.md)다. Windows 패키지 검수는 기존 `sample-project`를 사용한다. 패키지 준비와 실행은 [Classic 안내](../../README.md)를 참고한다.

| 위치 | 편집 대상 |
|---|---|
| Hierarchy의 `[ClassicBootstrap]` | 작품 폴더, 무대, 오디오, 입력과 UI 연결 |
| Hierarchy의 `[StageCanvas]` | 인물과 배경, 화면 효과가 놓이는 무대 |
| `KedUICanvas/RootLayer` | TitleScreen, PlayScreen 프리팹 인스턴스 |
| `KedUICanvas/PanelLayer` | 메뉴와 패널, 각 패널의 하위 페이지 |
| `KedUICanvas/OverlayLayer` | UI/Overlays의 보조창 8개와 자동 저장 알림 프리팹 |
| `KedUICanvas/KedOptionItem` | 선택지 개수에 맞춰 복제하는 비활성 원본 |
| `UI/Screens/<화면>/Presentation` | 화면별 Presentation과 울트라와이드 레이아웃 패치 |
| `UI/Fonts`, `UI/Texts` | 글꼴 묶음과 언어별 UI 문구 |
| `UI/Runtime` | 화면 등록과 동작, 입력 및 게임 흐름 |
| `Scripts` | 초기화, 스토리 진행, 무대와 패키징 |
| `Settings` | 대사창 배치, 화자 정책, 초상화와 오디오 믹서 |

모든 등록 화면은 UI/Screens의 화면별 Prefabs 폴더에 있다. 씬에서 직접 수정한 경우 작업용 위치와 활성 상태를 제외한 디자인 변경만 해당 화면 프리팹에 적용한다. 편집 모드에서 원하는 화면과 부모를 켜고 씬을 저장한다. 실행 시 호스트가 비활성 화면까지 등록하고 표시 상태를 초기화한다. 화면 내 참조는 하위 오브젝트의 이름을 사용하므로 이름을 바꾼 뒤에는 `Tools/KED/Validate UI`로 확인한다.
