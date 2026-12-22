# KED Classic

## VS 작업판

인계된 소스는 로컬 `work/vs00-vs05`의 파일과 형제 패키지를 함께 사용합니다. 아래 dev 복제 절차는 공개된 기준판용입니다. `python scripts/build-windows.py --check`로 작업판을 검증하고 Windows에서는 `--check`를 `--unity "Unity.exe의 절대 경로"`로 바꾸면 L03 패키지를 만듭니다. 기존 메뉴 패키징과 직접 실행 인수는 유지합니다. /2로 고정된 작품은 Studio 또는 KedStart로 여세요.


Unity 6000.3.16f1 · .NET 8. Git Bash에서 아래 명령으로 개발용 작업 폴더를 준비합니다.

```bash
git clone --branch dev https://github.com/123456789qwaszx/ked-template-classic.git
cd ked-template-classic
bash scripts/setup-local-packages.sh
```

Classic과 네 저장소(ked-command-executor, ked-progression-runtime, UIPresentationFlow, ked-presentation-runtime)를 같은 부모 폴더 아래에 둡니다. 스크립트는 새로 복제한 패키지를 지정된 커밋으로 맞춥니다. 기존 체크아웃은 수정하지 않으므로 버전 차이 경고가 뜨면 현재 작업부터 확인하세요. T02-02 ZIP의 패키지 폴더는 당시 버전의 스냅샷입니다. 새로 시작할 때는 별도 빈 폴더를 권장합니다.

로컬 패키지 경로와 잠금 파일은 `python3 ../ked-presentation-runtime/scripts/verify-template.py`로 검사할 수 있습니다.

## UI 원본과 게임 에셋

공통 패키지 두 개를 설치 스크립트가 함께 준비합니다. 기존 작업 폴더를 사용한다면 Unity를 닫고 스크립트가 지정한 커밋과 일치하는지 확인합니다. `UIPresentationFlow`는 독립 저장소로, `Ked.NovelUI`는 Presentation과 같은 저장소로 연결됩니다.

- `Assets/KedUI/Screens`와 `Assets/KedUI/Common/Fonts`에 Classic용 화면 프리팹, 화면별 Presentation, 글꼴 묶음 및 SDF가 들어 있습니다. 기존 GUID를 유지했으므로 처음 열 때 다시 생성할 필요가 없습니다.
- `Assets/Samples/UI/App`은 캔버스, 게임 동작, 텍스트와 빌드를 관리합니다. `Tools/Ked UI/Validate Sample UI`로 검사합니다.
- `Tools/Ked UI/Build Sample UI`는 게임 쪽 화면 프리팹을 다시 만듭니다. 수동 편집한 프리팹은 덮어쓰므로 먼저 변경 사항을 확인합니다. 기존 Presentation과 대사창 배치 DB를 유지하며 패키지의 그림과 원본 글꼴은 수정하지 않습니다.

## 템플릿별 환경설정

Classic의 설정은 `Assets/Samples/UI/App`에서 수정합니다. 공통 UI Kit의 기본 패널을 사용하는 경우 `Editor/KedUIAssets.cs`의 `ViewTypes`에서 원하는 설정 페이지만 남기고 UI를 다시 빌드합니다. 예를 들어 음량과 대사만 쓰는 파생 템플릿은 `PlaybackSettingsPage`, `DisplaySettingsPage`를 목록에서 제외합니다. 기본 패널과 페이지 한 개 이상은 유지합니다. 빌더는 사용자가 편집한 기존 에셋을 자동 삭제하지 않습니다.

| 변경할 내용 | Classic에서 수정할 파일 |
|---|---|
| 설정 키와 직렬화 | `Runtime/Flow/KedSettings.cs` |
| 기본값, 값 범위, 배속 후보, 탭별 초기화 | `Runtime/Flow/SettingsState.cs` |
| 탭 선택, 입력 연결, 런타임 적용 | `Runtime/Flow/KedUIFlow.Settings.cs` |
| 페이지와 인물 목록, 자체 패널 제작 | `Editor/KedUIBuild.cs`, `Editor/KedUIAssets.cs` |
| 퀵메뉴 배속과 기록 탭 음성 연동 | `Runtime/Flow/KedUIFlow.Play.cs`, `Runtime/Flow/KedUIFlow.Record.cs` |

현재 Classic은 네 탭을 모두 사용합니다. 탭을 숨겨도 설정을 읽고 적용하는 코드와 재생 단축키는 유지됩니다. 특정 설정 자체를 빼려면 `ApplySettings`와 해당 입력 연결도 함께 조정합니다. 기본 화면의 슬라이더는 `KedSettingRanges`를 사용하며 배속 버튼과 개별 음성 행은 각각 최대 3개입니다. 추가 탭이나 다른 범위가 필요하면 템플릿에서 자체 화면과 동작을 작성합니다.

기존 설정은 PlayerPrefs의 `KedUI.*`에 보관합니다. 채널 음량은 런타임의 `AudioVolumeSettings`가 `Volume_BGM`, `Volume_SFX`, `Volume_Voice`에 별도로 저장합니다. 개별 음성은 기본 목록이 비어 있으며 현재 UI 값 저장과 기록 탭 연동까지만 지원합니다. 실제 인물별 오디오 출력은 별도 연결이 필요합니다.

Unity EditMode의 `SettingsTemplateTests`는 설정 탭을 일부만 사용하는 조합과 독립적인 음성 목록을 검사합니다.

## 재생 화면 검사

Unity Test Runner의 EditMode에서 `PlayScreenAdaptersTests`를 실행합니다. 실제 캔버스에 연결한 프리팹으로 대사창과 누적형 텍스트, 메신저와 이미지 조회 함수, 선택지의 잠금과 중복 제출을 확인합니다. 같은 테스트에서 퀵메뉴 접기와 HUD 숨기기·복원, 재진입 후 중복 구독 및 해제도 검사합니다.

공통 `PlayScreenControls`가 진행, 자동, 배속, 한 줄 롤백, HUD, 입력 차단을 처리합니다. Classic은 배속 설정을 저장하고 챕터 이름과 타이틀 전환 상태를 제공하며 메뉴와 백로그를 엽니다. `dotnet test tests/PlayerRuntime -c Release`는 화면과 호스트 대역으로 조작 및 입력 시점을 검사합니다.

## 시스템 메뉴와 모달

`KedUIFlow.Menu.cs`에서 메뉴 항목별 표시·활성 조건과 버튼 동작을 결정합니다. Classic은 저장 서비스가 있으면 저장과 불러오기를 함께 표시하고, 저장 가능한 시점과 에피소드 건너뛰기 가능 여부를 따로 판단합니다. 파생 템플릿에서는 `ShowSave`와 `ShowLoad` 등을 독립적으로 바꿀 수 있습니다. 단축키와 편집기 기능은 별도로 관리합니다.

확인·안내창은 공통 `ModalControls`를 사용합니다. 새 패널은 `KedUIFlow.PushPanel<T>`로 열어 기존 화면으로 복귀할 때도 구독이 정리되도록 합니다. 저장·로드, 과거 분기, 타이틀 전환 등 수락 이후의 동작은 Classic이 맡습니다. Unity EditMode의 `MenuModalTests`로 버튼 표시와 창이 겹치는 경우를 검사합니다.

## 백로그 이동 범위

`Assets/Samples/UI/App/Runtime/Flow/KedUIFlow.Backlog.cs`의 `PlayerBacklogJumps`에서 플레이어에게 보일 이동 버튼을 정합니다. 세 경우 모두 기록 열람과 음성 다시 듣기를 유지합니다.

| 값 | 플레이어 이동 |
|---|---|
| `None` | 이동 버튼과 이동 안내 숨김 |
| `CurrentScene` | 현재 장면에서 이전 대사로 되감기 |
| `All` (Classic 기본값) | 현재 장면 되감기와 복원 가능한 과거 장면에서 새 회차 시작 |

과거 장면을 선택하면 Classic이 확인을 받은 뒤 `ManualSaveFlow`로 회차를 분기합니다. 취소하면 백로그에 머뭅니다. 편집기의 현재 장면 이동은 `TryJumpInCurrentSceneAsync`로 요청할 수 있습니다. Story Tools의 줄 이동과 시간 미리 보기는 기존 `GoTo`와 `TrySeekPreview`를 사용합니다.

.NET의 `BacklogControlsTests`는 실제 재생 제어기, 백로그, 롤백 기록과 시크를 사용합니다. Unity EditMode의 `BacklogPanelTests`는 실제 프리팹에서 행을 재사용할 때 이동 버튼과 음성 버튼을 독립적으로 표시하는지 검사합니다.

## 저장·불러오기

`KedUIFlow.Record.cs`는 탭과 전환 시 닫을 화면을 정합니다. 슬롯 조작은 공통 `SaveSlotControls`에 연결합니다. `SampleBootstrap`이 구성한 저장 브리지 한 개를 장면 경계, 이어하기와 수동 슬롯이 함께 사용합니다. 기록 화면이 없어도 저장 기능은 동작합니다.

- 이어하기는 활성 회차를 다시 엽니다. 슬롯 불러오기와 과거 장면 분기는 원본을 남겨 두고 새 회차를 만듭니다.
- Classic은 추가 게임 상태를 사용하지 않습니다. 기존 저장 폴더, 콘텐츠 버전 및 연출 기억 문자열을 유지합니다.
- 저장 가능 시점을 제한하려면 `ManualSaveFlow.AllowManualSave`에 조건을 연결합니다. 저장 탭 및 메뉴 표시 여부는 템플릿이 결정합니다.
- 변경 전후의 실제 호출 순서와 책임은 Presentation 패키지의 `Documentation~/T04-02B-4D-Saves.md`에 정리했습니다.

## 실행

Unity Hub에 이 저장소를 등록하고 `Assets/Samples/Scenes/PresentationSample.unity`를 엽니다. 기본 프로젝트는 [모래 시장](sample-project/README.md)입니다. 공통 재생은 Presentation 패키지에서, 게임 진입과 종료, UI, 저장, Studio 연결, Windows 패키징은 이 저장소에서 관리합니다.

```bash
dotnet test tests/PlayerRuntime -c Release
dotnet run --project tests/SaveLifecycle -c Release
```

## Unity에서 확인할 항목

1. Console에서 컴파일 및 누락된 스크립트 오류를 확인한다. 빌드 목록의 기본 씬과 런타임 프리셋도 확인한다.
2. 타이틀에서 이야기를 열고 챕터 선택 시 한 회차가 생성되는지 확인한다. 마지막 장면 저장 후 끝 카드가 한 번 열려야 한다.
3. 중간 선택 직후 저장 및 재개, 롤백, 확정된 과거 장면에서 회차 분기를 확인한다.
4. Studio에서 줄 미리보기 시 게임 저장이 변경되지 않는지 확인한다. Windows 빌드에서 동일 경로를 반복한다.

기존 이관본에서 Unity 재생, Windows 검사 빌드, Story Tools 실시간 카메라 수정이 확인됐습니다. 변경 후에는 Unity 메뉴의 **Ked → Player → 실시간 시크 검증용 Player 빌드**로 새 검사본을 만들 수 있습니다. 이 빌드는 기본 Player 등록을 갱신하지 않으며 검사 폴더에 별도로 저장합니다.

기존 KedPlayer 이름과 release.json의 도구 식별자를 유지했습니다. 독립적인 런처 배포 규격과 일반 릴리스 패키징은 별도 검증 대상입니다.

## GE03 · Classic 0.7.1

Launcher dev `b110bb6`과 편집 세대 1을 사용합니다. `Editor/dialogue.json`은 설치본의 대화 편집 명세입니다. 작품 루트의 `game/ui/overrides.json`만 읽으며 배포 실행에서는 시작할 때 한 번, 작업 중에는 포커스 복귀와 변경 시 확인합니다. 개인 설정·진행 저장과 독립적입니다.

- `dialogue.bottom`은 0~360, `size`는 16~60의 정수입니다. 시안 기준은 1600×900, 아래 여백 46, 본문 27입니다. 창이 없는 자막에는 적용하지 않습니다. 일반 창은 앵커에서 여백 차이만큼 이동합니다. 글자 배율은 한 번 곱하고 긴 줄은 기존 85% 하한과 스크롤을 따릅니다.
- `image`는 작품 상대 경로 `game/ui/images/<소문자 SHA-256>.png`입니다. 최대 8 MiB, 4096×2048, 8비트 RGB/RGBA 단일 비인터레이스 PNG를 늘려 표시합니다. 키 제거로 상속하며 실패하면 세 속성 모두 직전 상태를 유지합니다.
- `design`은 원문 지문에 귀속됩니다. 해석 성공 후 pending, 대사 표면의 렌더링 확인 후 displayed, 실패 시 rejected와 속성·사유가 옵니다. 원문 자체를 안전하게 읽을 수 없으면 로컬 경고를 남기고 지문을 추정하지 않습니다. 대사 편집은 타자기 완료 후에만 가능합니다.
- `dotnet test tests/PlayerRuntime -c Release`로 공통 판독과 스탯·조건을 검사합니다. 형제 폴더의 ked-launcher를 `b110bb6`으로 준비한 경우 .NET 10에서 `dotnet run --project tests/LauncherInterop -c Release -- fixture-reports.json`으로 실제 송수신기를 연결합니다. 이 시험의 장면과 렌더 완료 신호는 시험 입력입니다. 실화면 검사는 공통 패키지 `scripts/TEMPLATE-BUILD.md`를 따릅니다.
