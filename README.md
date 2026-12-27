# KED Classic

## R03 리소스 검사

빌드 전 PowerShell 7.2 이상과 형제 저장소의 `ked-story-tools/artifacts/R03/cli/st.exe`를 준비합니다. 다른 위치에서는 `KED_ST`에 실행 파일 경로를 지정합니다. CLI 옆의 `Ked.AssetKeys.dll`과 Presentation Runtime에 포함된 DLL의 SHA-256이 일치해야 합니다. Unity에는 Runtime 패키지만 연결합니다.

`python scripts/build-windows.py --check --output Builds/R03`로 두 원본의 대본과 `game/template-assets.json`을 검사합니다. 오디오 키는 `shore`처럼 작성합니다. 타이틀 로고, 음악 표지와 `game/ui` 파일은 UI 전용 경로로 관리합니다.

## L08 단일 작품

한 작품의 원고는 `story/project.vnproject.json`과 `story/chapters/`에 있습니다. Player는 `game/script/index.json`의 순서와 시작점, 같은 폴더의 진행·대사·샷 모션을 읽습니다. 공용 모션과 이모지는 `game/`, 적용한 대화창은 `game/ui/`에 둡니다. 패키지의 Starter와 견본은 생성 재료입니다. Launcher가 작품마다 `ked-project/2` 명세와 ID를 발급합니다.

```powershell
python scripts/build-windows.py --check --output Builds/L08-check
python scripts/build-windows.py --unity "C:/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe" --output Builds/L08 --capture
python scripts/test-l08-player.py Builds/L08/templates/ked-template-classic/0.7.2/template Builds/L08/classic
```

실물 검사는 형제 저장소 `ked-launcher/docs/L08`의 classic 견본을 임시 폴더에 복사합니다. 같은 출력 위치에 기존 패키지가 있으면 새 출력 폴더를 지정합니다. 배포본에는 제작 원고와 `.ked/`를 넣지 않습니다.

- 게임 홈은 `KedPlayer.exe --project "D:\KED\작품" --ked-launch studioHome`으로 엽니다. 배포 명세에서는 `distributionHome`만 허용합니다.
- 시작 미리보기는 `previewStart`, 대사 이동은 `previewLine --preview-line line:sf01_005`, 시각 이동은 `seek --preview-line line:sf01_005 --at-us 600000`입니다. 인물 확인은 `stand --stand <인물 키>`입니다.
- 제작 요청과 잠금은 `.ked/`에 둡니다. 영구 저장 위치는 사용자 데이터 아래 `saves/<studio|release>/<projectId>/<templateId>/<saveVersion>/`입니다. 미리보기로 시작한 프로세스와 Unity의 견본 재생은 임시 저장소를 씁니다.

Unity 6000.3.16f1 · .NET 8. Git Bash에서 아래 명령으로 개발용 작업 폴더를 준비합니다.

```bash
git clone --branch dev https://github.com/123456789qwaszx/ked-template-classic.git
cd ked-template-classic
bash scripts/setup-local-packages.sh
```

Classic과 네 저장소(ked-command-executor, ked-progression-runtime, UIPresentationFlow, ked-presentation-runtime)를 같은 부모 폴더 아래에 둡니다. 스크립트는 새로 복제한 패키지를 지정된 커밋으로 맞춥니다. 기존 체크아웃은 수정하지 않으므로 버전 차이 경고가 뜨면 현재 작업부터 확인하세요. T02-02 ZIP의 패키지 폴더는 당시 버전의 스냅샷입니다. 새로 시작할 때는 별도 빈 폴더를 권장합니다.

로컬 패키지 경로와 잠금 파일은 `python3 ../ked-presentation-runtime/scripts/verify-template.py`로 검사할 수 있습니다.

## 여름 주파수 재생

Unity에서 [Classic 씬](Assets/Classic/Scenes/Classic.unity)을 열고 Play → **처음부터**를 누릅니다. [여름 주파수](summer-project/README.md)의 첫 장면인 등대 방송실이 열립니다. 챕터 수와 관계없이 목차의 startChapterId에서 시작합니다. 기존 회차가 있으면 새 게임을 시작하기 전에 확인을 받습니다.

기존 [모래 시장](sample-project/README.md)을 확인하려면 ClassicBootstrap의 Project Folder를 `sample-project`로 바꿉니다. Windows 패키지는 여름 주파수를 사용합니다.

## 여름 주파수 UI 견본

Unity 편집 모드에서 **Ked → Classic → 여름 주파수 UI 견본 열기**를 선택합니다. 현재 씬 옆에 임시 씬이 열립니다. 1600×900 캔버스에서 실제 프리팹 인스턴스와 글꼴, 버튼 상태를 비교할 수 있습니다. 다시 열면 같은 견본으로 이동합니다. 검토가 끝나면 Hierarchy에서 견본 씬만 저장하지 않고 닫으세요. 게임 씬과 빌드 목록에는 추가되지 않습니다.

[Common/Summer](Assets/Classic/UI/Common/Summer)는 Classic 전용입니다. 각 화면의 프리팹과 Presentation은 기존 위치에서 편집합니다. 견본의 문구와 상태를 게임에 일괄 적용하지 마세요. 새 화면에서 필요한 요소만 가져와 해당 화면의 동작과 연결합니다.

| 편집할 대상 | 원본과 동작 |
|---|---|
| 버튼 | Prefabs의 PrimaryButton, SecondaryButton, DangerButton, TabButton. 클릭은 Button.onClick에 연결합니다. KedButton.SetSelectedLook은 선택값을 표시하고 주황색 테두리는 현재 포커스를 표시합니다. SetInteractable(false)는 비활성 그림과 글자색을 적용합니다. |
| 설정 | Panel의 Header/Title과 Content를 편집합니다. Slider는 0~100을 예로 사용합니다. Toggle의 초기값은 KedToggleSwitch.SetWithoutNotify로 반영합니다. |
| 대화 | Dialogue의 Window, Nameplate, Body, Next를 독립적으로 배치합니다. 이 견본은 외형을 확인하는 용도입니다. 실제 진행과 페이지 처리는 PlayScreen이 담당합니다. |
| 글자 | TitleText 36, BodyText 26, CaptionText 19. 기존 Noto Sans KR Bold와 Medium을 참조하며 자동 축소는 꺼져 있습니다. |
| 그림 | Sprites의 테두리와 모서리는 Image의 Sliced 설정과 함께 사용합니다. Icons는 흰색 마스크이며 각 Image의 Color로 색을 지정합니다. |

Unity Test Runner의 EditMode에서 `ClassicReadingTests`와 `ClassicSummerControlsTests`를 실행할 수 있습니다. 긴 대사는 PgUp/PgDn으로 앞뒤 페이지를 확인하고, 글자 크기를 바꾼 뒤 읽던 대목이 유지되는지 확인하세요. H로 숨긴 화면은 H 또는 Space로 복원합니다.

## UI 원본과 게임 에셋

Unity에서 **Tools → KED → UI Screens**를 열고 화면 키, 오브젝트 이름, 클래스명 또는 역할로 검색합니다. **씬 선택**은 비활성 화면도 원래 편집 위치에서 보여 주며 활성 상태를 바꾸지 않습니다. 배치 확인이 필요하면 Hierarchy에서 화면과 부모를 켜세요. 실행할 때 화면 루트의 위치는 (0, 0)으로 돌아갑니다. 자식 배치는 유지됩니다.
**Presentation**은 캔버스에 연결된 에셋을 선택하고 **C#**은 화면 스크립트를 엽니다. **전체 검사**에서 누락이나 중복이 보고되면 화면의 UIViewKey와 KedUIHost의 presentations를 대조하세요. 잘못된 연결은 시작 단계에서 오류로 처리합니다.

화면 코드는 이 프로젝트의 `Assets/Classic/UI/Screens/<화면>/Scripts`, 재생 연결은 해당 화면의 `Playback`에서 관리합니다. `Ked.Samples.UI` 이름은 기존 씬 참조를 보존하기 위해 유지합니다.

- [Classic 씬](Assets/Classic/Scenes/Classic.unity)의 Hierarchy에서 `KedUICanvas`를 펼칩니다. 등록 화면 21개는 각 화면 폴더의 Prefabs에 있습니다. 작업 중 여러 화면을 켜서 펼쳐 두거나, 씬에서 바로 디자인을 수정할 수 있습니다.
- 예를 들어 `RootLayer/PlayScreen/SafeAreaRoot/HudRoot/DialogueFrame`에서 대화창을 편집합니다. 편집하려는 화면과 상위 오브젝트를 켜면 됩니다. Play Mode에 들어가면 화면이 초기화됩니다.
- `Assets/Classic/UI/Screens/<화면>/Presentation`에 화면별 Presentation과 울트라와이드 패치가 있습니다. 실행 중 레이아웃이 다시 적용되는 항목은 해당 Spec도 확인하세요. 글꼴과 문구는 `UI/Fonts`, `UI/Texts`에 있습니다.
- 화면 수정 후 `Tools/KED/Validate UI`를 실행합니다. [화면 구성](Assets/Classic/README.md)을 참고하세요.

### 씬에서 직접 수정하기

1. **씬 선택**으로 편집할 화면을 찾고 부모와 화면을 켭니다. 필요하면 화면 루트를 옆으로 옮깁니다.
2. 자식 배치나 디자인을 수정합니다. Inspector의 Overrides에서 디자인 변경만 선택하여 해당 화면 원본에 Apply합니다. 작업용 루트 위치와 활성 상태가 함께 반영되지 않도록 Apply All의 대상을 확인합니다.
3. 아래 중첩 페이지를 바꾸는 경우 페이지 프리팹을 대상으로 선택합니다. 부모 패널을 대상으로 적용하면 해당 패널에만 오버라이드가 남습니다.
4. 씬을 저장하고 **전체 검사**를 실행합니다. 원본 누락이나 참조 오류는 수정해야 합니다. 씬에 남아 있는 디자인 변경은 경고로 안내합니다.

| 부모 패널 | PageRoot 아래의 독립 프리팹 |
|---|---|
| RecordPanel | SavePage, LoadPage, CharactersPage, TipsPage |
| SettingsPanel | AudioSettingsPage, DisplaySettingsPage, PlaybackSettingsPage, TextSettingsPage |
| ExtraPanel | AlbumPage, CGPage |

**프리팹** 버튼으로 개별 원본만 열어도 됩니다. 선택지 복제 원본은 씬에서 수정합니다. OverlayLayer의 보조창과 알림도 화면 탐색 창에서 검색할 수 있습니다.

### 타이틀 편집 규칙

**Tools → KED → UI Screens**에서 Title을 검색합니다. **씬 선택**은 RootLayer의 인스턴스로 이동합니다. **프리팹**을 누르면 [TitleScreen.prefab](Assets/Classic/UI/Screens/Title/Prefabs/TitleScreen.prefab)이 열립니다. 화면 스크립트와 Presentation은 같은 Title 폴더의 Scripts와 Presentation에 있습니다.

- 씬에는 작업용 루트 위치와 활성 상태만 남깁니다. 실행 시 루트 위치가 초기화됩니다. 자식 배치, 글꼴, 색상, 버튼은 씬에서 수정한 뒤 해당 항목만 원본에 Apply할 수 있습니다.
- 타이틀 표지와 로고는 열린 Classic 씬의 Project Folder에서 임시로 읽습니다. 씬이 열려 있지 않으면 `summer-project`를 사용합니다. 파일을 교체했다면 **Tools → KED → Refresh Title Preview**로 다시 읽습니다. 씬과 프리팹에는 작품 그림을 저장하지 않습니다.
- 디자인 변경은 프리팹 하나에만 기록되어야 합니다. 프리팹을 저장한 뒤 전체 검사로 화면 연결과 씬 오버라이드를 확인합니다.
- Classic의 Refs는 하위 오브젝트 이름으로 연결됩니다. 이름을 바꾸면 TitleScreen.Refs도 확인합니다. 제목과 이어하기 상태, 복구 버튼은 게임 데이터에 따라 바뀝니다.
- `Frame`은 1600×900입니다. `Cover`와 `Logo`는 그림 비율을 유지합니다. 바깥 여백에는 `Overhang`이 같은 표지를 확대해 표시합니다. 재생 시 밉맵 복사를 지원하면 작은 밉 레벨을 사용해 여백을 부드럽게 표시합니다.
- 로고가 없을 때의 제목 크기는 `TitleFallback/Brand`의 TMP Auto Size Max에서 조절합니다. 메뉴 간격은 `MenuColumn`의 Vertical Layout Group에서 Spacing을 조절합니다. 각 행의 Rest와 Focus 아래에서 아이콘과 보조 문구를 편집합니다. 포커스를 옮겨도 다른 행의 위치는 유지됩니다.

작품 폴더에서 다음 파일을 교체하면 프리팹을 바꾸지 않고 같은 타이틀을 재사용할 수 있습니다.

| 경로 | 용도 | 생략한 경우 |
|---|---|---|
| `assets/backgrounds/cover.png` | 표지. 16:9 권장 | 하늘색 배경을 표시합니다. |
| `assets/title/logo.png` | 투명 배경 로고. 여름 주파수는 1648×740 | 작품명을 글자로 표시합니다. 견본을 복제해 작품명을 바꾸면 이 그림도 교체하거나 제거합니다. |
| `assets/audio/title.wav` | 왼쪽 하단에서 켜고 끄는 타이틀 음악 | 첫 장이 `summer_frequency_01`인 견본은 `assets/audio/shore.wav`를 재사용합니다. 그 외에는 버튼을 숨깁니다. |

처음에는 처음부터, 진행 중에는 이어하기, 완독 후 공개한 자료가 있으면 감상을 먼저 선택합니다. 이어하기 목록이 사라지면 호환되는 미완료 회차를 확인한 뒤 기록 복구를 제안합니다. 정상적인 직전 회차 전환은 타이틀에서 불러오기를 열어 실행합니다. 두 동작 모두 확인 후 타이틀에서 기다리며 수동 슬롯을 유지합니다. 종료 버튼, Esc, 우클릭으로 종료 확인창을 열면 취소가 먼저 선택됩니다.

### 보조창 편집

보조창은 기존 UIPF 패널 스택과 별도로 동작합니다. 표시 중인 창이 바뀌면 이전 창의 입력 연결을 해제하고 창을 닫을 때 이전 화면의 포커스를 복원합니다. 자동 저장 알림은 입력을 차단하지 않습니다.

| 기능 | 편집할 원본 |
|---|---|
| 확인 및 저장 재시도 | ConfirmDialog, RetryDialog |
| 저장 관리 및 이름 변경 | SaveManagerDialog, RenameDialog |
| 해상도 및 인물별 음성 | ResolutionDialog, VoiceDialog |
| 그림 확대 및 후일담 | ArtworkDialog, EpilogueDialog |
| 자동 저장 실패 표시 | AutoSaveWarning |

기존 ConfirmPanel과 NoticePanel은 UIPF 패널입니다. 보조창은 개별 Presentation 없이 프리팹에서 디자인을 관리합니다.

### 작품별 화면 설정과 템플릿 기본값

작품 제작자는 KED Launcher에서 지원하는 화면 설정을 편집합니다. 현재 대화창은 작품의 설정을 읽어 기본 배치에 적용합니다. 보조창 편집은 아직 런처에서 지원하지 않습니다.

템플릿 개발자는 Classic 씬의 KedUICanvas에서 기본값을 관리합니다. OverlayLayer에는 확인, 저장 재시도, 해상도, 저장 관리, 이름 변경, 인물별 음성, 그림 확대, 후일담 창과 자동 저장 알림이 있습니다. 각 보조 화면의 프리팹과 스크립트는 `Assets/Classic/UI/Overlays/<화면 이름>`에 함께 있습니다. 해당 컴포넌트에서 버튼과 문구를 연결합니다. 갤러리와 페이지별 버튼은 해당 페이지 프리팹에서 연결합니다.

- 보조창을 편집용으로 펼쳐 두어도 실행 시 닫히며 창 루트의 위치만 초기화됩니다. 카드와 버튼 배치는 유지됩니다.
- 음성은 Rows, 갤러리는 Tiles의 순서와 개수로 페이지를 구성합니다. 수동 저장과 불러오기는 각 페이지의 SlotGrid에 12개 카드를 배치하고 선택 상세를 Detail에서 편집합니다.
- 데이터와 상태에 따른 문구, 활성 여부, 이미지 교체, 입력 동작은 각 Flow가 담당합니다. 화면 배치나 스타일을 코드로 다시 생성하지 않습니다.

## 템플릿별 환경설정

Classic의 설정 코드는 `Assets/Classic/UI`에 있습니다. 설정 페이지는 씬의 `KedUICanvas/PanelLayer/SettingsPanel`에서 편집합니다. 페이지 구성을 바꾸면 호스트의 Presentations 목록과 설정 탭 연결도 함께 맞춥니다.

| 변경할 내용 | Classic에서 수정할 파일 |
|---|---|
| 설정 키와 직렬화 | `Runtime/Flow/KedSettings.cs` |
| 기본값, 값 범위, 배속 후보, 탭별 초기화 | `Runtime/Flow/SettingsState.cs` |
| 탭 선택, 입력 연결, 런타임 적용 | `Runtime/Flow/KedUIFlow.Settings.cs` |
| 페이지와 인물별 음성 목록 | `Screens/Settings/Prefabs`와 `Overlays/VoiceDialog` |
| 퀵메뉴 배속과 기록 탭 음성 연동 | `Runtime/Flow/KedUIFlow.Play.cs`, `Runtime/Flow/KedUIFlow.Record.cs` |

Classic은 텍스트, 재생, 사운드, 화면, 조작 순서로 탭을 표시합니다. `Screens/Settings/Prefabs/SettingsPanel.prefab` 아래에 각 페이지를 배치하고 화면과 조작은 `DisplaySettingsPage`에서 전환합니다. 텍스트의 실제 크기 미리보기는 같은 입력 컨트롤을 옮겨서 사용합니다. 대화창 불투명도와 서술 배경 어둡기를 따로 조정할 수 있습니다. 텍스트, 재생, 사운드에서 기본값을 복원하면 현재 탭만 초기화됩니다.

기본 설정은 PlayerPrefs의 `KedUI.*`에 보관하고 채널 음량은 런타임의 `AudioVolumeSettings`에서 저장합니다. `KedUIFlow.Voices.cs`가 대본과 사운드 파일을 대조해 미리 들을 항목을 찾습니다. 음성이 없는 작품에서는 음성 항목을 숨기고, 인물별 목록과 음성 미리 듣기는 읽은 대사만 사용합니다.

창 모드와 해상도는 빌드에서 변경합니다. 적용 후 15초 안에 확정하지 않으면 기존 설정으로 돌아갑니다. 조작 탭은 현재 단축키 안내용입니다. 키 동작을 바꿀 때는 해당 입력 처리와 `Texts/KedUITexts.csv`의 안내를 함께 수정합니다.

Unity EditMode의 `ClassicSettingsTests`에서 설정 프리팹을 열어 실제 크기 미리보기, 두 배경 값의 독립성, 음성 유무에 따른 항목 표시와 화면·조작 전환을 검사합니다.

## 본편 화면 편집과 검사

[PlayScreen](Assets/Classic/UI/Screens/Play/Prefabs/PlayScreen.prefab)의 `SafeAreaRoot/HudRoot`에서 본편을 편집합니다. 씬에 펼쳐 둔 화면과 기존 Presentation을 그대로 사용합니다.

| 대상 | 편집할 곳 | 확인할 동작 |
|---|---|---|
| 대화창과 이름표 | `DialogueFrame`과 [대사 배치](Assets/Classic/Settings/KedSurfaceLayoutPresetDB.asset)의 `bottom`, `speaker_bottom` | 본문과 화자의 위치·글자 크기를 양쪽에 맞춥니다. 이름표 여백은 프리팹의 판과 화자 영역에서 읽습니다. |
| 누적 서술 | `StackRoot` | `#stack`으로 문장을 쌓고 `#nvlpage`에서 비웁니다. 청록색 표시와 다음 표시는 현재 문단을 따라갑니다. |
| 빠른 조작 | `QuickMenu` | 고정하면 다음 대사에서도 펼친 상태를 유지합니다. 저장은 수동 슬롯 화면을 엽니다. |
| 선택지 | `OptionsRoot/ChoiceViewport`와 Classic 씬의 `KedUICanvas/KedOptionItem` | 목록이 길면 스크롤됩니다. 메뉴를 열었다가 닫아도 선택 위치가 유지되어야 합니다. |

Unity Test Runner의 EditMode에서 `ClassicReadingTests`, `ClassicChoiceTests`, `ClassicReadingPanelTests`를 실행합니다. 실제 글꼴과 프리팹으로 페이지 넘김, 선택지 잠금과 포커스, 메뉴와 대화 기록 상태를 확인합니다. `dotnet test tests/PlayerRuntime -c Release`는 화면과 호스트 대역으로 조작 및 입력 시점을 검사합니다.

## 시스템 메뉴와 모달

`KedUIFlow.Menu.cs`에서 메뉴 항목별 표시·활성 조건과 버튼 동작을 결정합니다. Classic은 저장 서비스가 있으면 저장과 불러오기를 함께 표시하고, 저장 가능한 시점과 에피소드 건너뛰기 가능 여부를 따로 판단합니다. 파생 템플릿에서는 `ShowSave`와 `ShowLoad` 등을 독립적으로 바꿀 수 있습니다. 단축키와 편집기 기능은 별도로 관리합니다.

확인·안내창은 공통 `ModalControls`를 사용합니다. 새 패널은 `KedUIFlow.PushPanel<T>`로 열어 기존 화면으로 복귀할 때도 구독이 정리되도록 합니다. 저장·로드, 과거 분기, 타이틀 전환 등 수락 이후의 동작은 Classic이 맡습니다. 메뉴 버튼은 `ClassicReadingPanelTests`, 확인·안내창은 `ModalControlsTests`로 검사합니다.

## 백로그 이동 범위

`Assets/Classic/UI/Runtime/Flow/KedUIFlow.Backlog.cs`의 `PlayerBacklogJumps`에서 플레이어에게 보일 이동 버튼을 정합니다. 세 경우 모두 기록 열람과 음성 다시 듣기를 유지합니다.

| 값 | 플레이어 이동 |
|---|---|
| `None` | 이동 버튼과 이동 안내 숨김 |
| `CurrentScene` | 현재 장면에서 이전 대사로 되감기 |
| `All` (Classic 기본값) | 현재 장면 되감기와 복원 가능한 과거 장면에서 새 회차 시작 |

과거 장면을 선택하면 Classic이 확인을 받은 뒤 `ManualSaveFlow`로 회차를 분기합니다. 취소하면 백로그에 머뭅니다. 편집기의 현재 장면 이동은 `TryJumpInCurrentSceneAsync`로 요청할 수 있습니다. Story Tools의 줄 이동과 시간 미리 보기는 기존 `GoTo`와 `TrySeekPreview`를 사용합니다.

.NET의 `BacklogControlsTests`는 실제 재생 제어기, 백로그, 롤백 기록과 시크를 사용합니다. Unity EditMode의 `ClassicReadingPanelTests`는 실제 프리팹에서 행을 재사용할 때 이동 버튼과 음성 버튼을 검사합니다.

## 저장·불러오기

`KedUIFlow.Record.cs`에서 화면과 입력을 연결합니다. `SaveSlotControls`가 선택한 기록을 다시 확인하고, `KedUIFlow.Slots.cs`가 이름 변경·복제·잠금·삭제와 확인창을 담당합니다. `ClassicBootstrap`에서 구성한 저장 브리지를 장면 경계, 이어하기, 수동·빠른 저장이 함께 사용합니다.

| 입력 | 동작 |
|---|---|
| F5 / F9 | 수동 저장 / 불러오기. 새로 열면 첫 빈칸 / 최신 유효 기록을 선택합니다. |
| F6 / F8 | 빠른 저장 / 빠른 불러오기. 첫 F6에서 확인한 뒤부터 전용 한 칸을 교체합니다. |
| 방향키, WASD, PgUp / PgDn | 카드와 쪽을 이동합니다. Tab과 Shift+Tab은 조작 영역을 이동합니다. |
| M, 카드의 점 세 개 | 선택한 번호를 관리합니다. 잠긴 기록은 불러오기·복제·잠금 해제만 가능합니다. |

타자 출력이 끝난 마지막 면에서 수동·빠른 저장을 허용합니다. 선택 대기 중에는 메뉴에서 불러오기를 열 수 있습니다. 불러오기는 줄 단위로 복원합니다. 직전 회차는 타이틀의 **불러오기 → 자동 기록**에서 확인 후 전환합니다.

작품의 저장 폴더에 있는 `classic/slots.json`은 수동 기록의 ID, 번호와 잠금을 보관합니다. 새 저장이나 복제 전에 번호를 예약하고, 재시작 시 기존 연결과 새 ID가 명확할 때만 확정합니다. 최초 전환 시 `classic/before-slots`에 원본 목록과 참조 본문, 작품 확인용 `work.id`를 남깁니다. 이 폴더를 함께 보관하세요. 번호를 확인할 수 없으면 수동 기록 수정을 막고, 유효한 원본만 최신순으로 불러옵니다. 이전 버전은 잠금 상태를 인식하지 못합니다.

`classic/quick.json`은 작품별 빠른 기록 한 건입니다. `classic/thumbs`에는 본문 키에 대응하는 주 무대 배경을 보관합니다. 그림이 없더라도 장면 정보와 대사는 남습니다.

- 이어하기는 활성 회차를 다시 엽니다. 슬롯 불러오기와 과거 장면 분기는 원본을 남겨 두고 새 회차를 만듭니다.
- Classic은 추가 게임 상태를 사용하지 않습니다. 콘텐츠 버전과 연출 기억 문자열을 검사합니다.
- 저장 가능 시점을 제한하려면 `ManualSaveFlow.AllowManualSave`에 조건을 연결합니다. 저장 탭 및 메뉴 표시 여부는 템플릿이 결정합니다.
- 변경 전후의 실제 호출 순서와 책임은 Presentation 패키지의 `Documentation~/T04-02B-4D-Saves.md`에 정리했습니다.

## 실행

Unity Hub에 이 저장소를 등록하고 `Assets/Classic/Scenes/Classic.unity`를 엽니다. 공통 재생은 Presentation 패키지에서, 게임 진입과 종료, UI, 저장, Studio 연결, Windows 패키징은 이 저장소에서 관리합니다.

```bash
dotnet test tests/PlayerRuntime -c Release
dotnet run --project tests/SaveLifecycle -c Release
```

## Unity에서 확인할 항목

1. Console에서 컴파일 및 누락된 스크립트 오류를 확인한다. 빌드 목록의 기본 씬과 런타임 프리셋도 확인한다.
2. 타이틀에서 처음부터를 눌렀을 때 한 회차가 생성되는지 확인한다. 마지막 장면 저장 후 끝 카드가 한 번 열려야 한다.
3. 중간 선택 직후 저장 및 재개, 롤백, 확정된 과거 장면에서 회차 분기를 확인한다.
4. Studio에서 줄 미리보기 시 게임 저장이 변경되지 않는지 확인한다. Windows 빌드에서 동일 경로를 반복한다.

기존 이관본에서 Unity 재생, Windows 검사 빌드, Story Tools 실시간 카메라 수정이 확인됐습니다. 변경 후에는 Unity 메뉴의 **Ked → Player → 실시간 시크 검증용 Player 빌드**로 새 검사본을 만들 수 있습니다. 이 빌드는 기본 Player 등록을 갱신하지 않으며 검사 폴더에 별도로 저장합니다.

설치 ZIP은 scripts/build-windows.py로 만듭니다.

## GE03 · Classic 0.7.1

편집 세대 1을 사용합니다. `Editor/dialogue.json`은 설치본의 대화 편집 명세입니다. 작품 루트의 `game/ui/overrides.json`만 읽으며 배포 실행에서는 시작할 때 한 번, 작업 중에는 포커스 복귀와 변경 시 확인합니다. 개인 설정·진행 저장과 독립적입니다.

- `dialogue.bottom`은 0~360, `size`는 16~60의 정수입니다. 시안 기준은 1600×900, 아래 여백 46, 본문 27입니다. 창이 없는 자막에는 적용하지 않습니다. 일반 창은 앵커에서 여백 차이만큼 이동합니다. 글자 배율은 한 번 곱하고 긴 줄은 기존 85% 하한과 스크롤을 따릅니다.
- `image`는 작품 상대 경로 `game/ui/images/<소문자 SHA-256>.png`입니다. 최대 8 MiB, 4096×2048, 8비트 RGB/RGBA 단일 비인터레이스 PNG를 늘려 표시합니다. 키 제거로 상속하며 실패하면 세 속성 모두 직전 상태를 유지합니다.
- `design`은 원문 지문에 귀속됩니다. 해석 성공 후 pending, 대사 표면의 렌더링 확인 후 displayed, 실패 시 rejected와 속성·사유가 옵니다. 원문 자체를 안전하게 읽을 수 없으면 로컬 경고를 남기고 지문을 추정하지 않습니다. 대사 편집은 타자기 완료 후에만 가능합니다.
- `dotnet test tests/PlayerRuntime -c Release`로 공통 판독과 스탯·조건을 검사합니다. L08 화면 응답을 지원하는 ked-launcher가 있으면 .NET 10에서 `dotnet run --project tests/LauncherInterop -c Release -- fixture-reports.json`으로 실제 송수신기를 연결합니다. 이 시험의 장면과 렌더 완료 신호는 시험 입력입니다. 실화면 검사는 공통 패키지 `scripts/TEMPLATE-BUILD.md`를 따릅니다.

## Classic 0.7.2 · 여름 주파수

Unity 씬과 Windows 조립기는 `summer-project/`의 `summer_frequency`를 사용한다. 설치 ZIP은 `sample-project/`와 `Starter/`에 같은 원고와 재생본을 넣고 작품 이름을 구분한다. 저장소의 `sample-project/`는 모래 시장 회귀 검사용으로 남긴다.

패키지의 minimumLauncher는 0.9.1이며 실제 연결에는 L08 지원이 필요하다. 대화창 편집 명세는 방송실 배경과 PlayScreen에 연결된 여름 대화창·이름판을 사용한다. 독립 인물 그림은 없다.

## GE07 · Windows 설치본과 대화창 검수

위의 형제 패키지를 준비한 뒤 Classic 프로젝트를 닫는다. Git, Python 3.10 이상과 .NET 10 SDK가 필요하다. Windows에서는 유효한 Unity 6000.3.16f1 라이선스와 Windows Build Support, 2100×900 창을 표시할 수 있는 데스크톱을 사용한다.

~~~powershell
python scripts/build-windows.py --ge07
~~~

- Unity Hub 기본 경로가 다르면 --unity "Unity.exe의 절대 경로"를 추가한다. 매번 새 출력 폴더를 만들고 위치를 표시한다. 상위 경로는 --output으로 지정한다.
- 형제 저장소 `ked-launcher`의 작업본에서 TemplateCheck와 KedStart를 빌드한다. 다른 체크아웃은 `--launcher 경로`로 지정한다. `ge07.json`에 기준 커밋, 작업본 변경 여부와 검사기 SHA-256을 기록한다.
- --ge07 --check는 소스, TCP 송수신과 검수 도구 빌드까지 실행한다. fixture-reports.json의 화면 완료와 장면은 시험 입력이다. 이 단계의 ge07.json에는 source-only를 기록한다.
- 전체 실행은 누적 서술 `sf01_004`에서 방송실과 `shore`를 확인하고 대화창이 돌아온 `sf01_005`에서 슬롯을 만든다. PNG, 여백 104와 본문 36을 적용하고 손상된 PNG 거절·복구, 본문과 전체 복원, 슬롯 지문과 불러온 대사를 확인한다. 006에서 갈라져 013에 합류하는 두 경로를 017까지 검사한다.
- 검사를 모두 통과하면 ge07.json에 windows-capture-passed를 기록하고 templates 아래에 설치 ZIP과 ked-template.sha256을 둔다. inspection/qa에는 캡처와 세션 정보를 제거한 Starter-studioHome.reports.json과 sample-project-studioHome.reports.json이 있다. 저장 폴더와 원본 로그는 공유하지 않는다. 제작 도구 없는 Windows PC에서의 배포본 실행은 별도 검수한다.

## 화면 폴더와 참조 규칙

`Assets/Classic/UI/Screens/<기능>`에서 한 화면에 필요한 파일을 찾습니다.

- `Scripts/<클래스>.cs`와 `Prefabs/<클래스>.prefab`의 이름을 맞춥니다. 화면 키는 `UIViewKey`에 선언하고 같은 기능의 `Presentation/<화면 키>Presentation.asset`을 씬의 KedUIHost에 한 번 등록합니다.
- 이름으로 찾는 고정 요소는 Refs에 선언합니다. Inspector로 연결하는 복합 컨트롤은 해당 화면 안의 자식으로 둡니다. 여러 화면이 쓰는 위젯은 `UI/Common/Scripts`에서 관리합니다.
- 화면 전환은 `UI/Runtime/Flow`, 씬 연결은 `UI/Runtime/KedUIHost.cs`, 편집 도구는 `UI/Editor`에 있습니다.
- 씬에 화면을 펼쳐 두고 자식의 변경만 해당 프리팹에 Apply합니다. 중첩 페이지는 페이지 원본에 적용합니다. 작업용 루트 위치와 활성 상태는 씬에 남겨 둡니다.
- 저장 후 **Tools → KED → Validate UI**로 검사합니다. Unity를 열기 전에는 `python scripts/verify-ui.py`로 저장된 연결을 확인할 수 있습니다.
