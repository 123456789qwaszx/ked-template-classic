# L09-R03-4 Classic 검증 결과

## 긴 경로 로딩 후속 검증 · 2026-12-27

**수정 후 통과.** 아래 최종 통합 검증 때 실패한 두 273자 PNG를 같은 위치에서 수정한 Classic Player로 다시 열었다. 두 작품 모두 그림 읽기 경고 없이 타이틀에 도달했다. 기존 ZIP은 그대로 두고 수정 패키지를 별도 경로에 만들었다. [Unity 종료 오류 조사](L09-R03-4-EXIT.ko.md)는 별개로 유지한다.

### 원인과 변경

- 기준 커밋은 `55c3d1c`이다. Windows x64, Unity 6000.3.16f1의 Mono에서 실제 273자 파일의 속성 및 길이 조회는 성공했다. 일반 절대 경로로 열 때는 `DirectoryNotFoundException`(0x80070003)이 발생했다. 같은 파일에 Windows 확장 경로를 사용하면 2,507,104바이트를 전부 읽었다. 두 프로젝트의 PNG 해시와 JSON은 정상이었다.
- `ProjectFilePath.ForIO`에서 Windows 절대 경로를 정규화한 뒤 로컬 및 UNC 확장 경로로 변환한다. 기존 확장 경로는 중복 변환하지 않는다. 상대 리소스 키, 작품 데이터, 파일명, 해시와 비 Windows 경로는 유지한다. DialogueDesign은 해시 이름, 링크, 용량과 PNG 유효성을 계속 검사한다.
- ClassicBootstrap이 game, script, assets에 같은 경로 형식을 사용한다. ProjectPictures, ProjectSounds, 타이틀·음악 표지, 캐릭터 설정, 엔딩과 감상 자료는 이 루트에서 읽는다. 공통 DLL이나 Runtime 소스는 수정하지 않았다.
- 최초 프로젝트 명세와 대본은 공통 TemplateLaunch가 먼저 읽는다. 일반 경로로 먼저 실행해 Studio 탐색 키를 유지하고, Windows에서 디렉터리를 찾지 못하거나 경로 길이 예외가 발생하면 같은 인수의 프로젝트 경로만 확장해 전체 검증을 다시 실행한다. LauncherInterop 시험은 ReadingChannel에 현재 작품의 TemplateBinding을 전달하도록 갱신했다.

### 검증 결과

로컬 증거는 `Builds/Long/` 아래에 있다. 길이는 확장 접두사를 더하기 전 절대 경로의 문자 수다.

|검사|결과|근거|
|---|---|---|
|Unity Mono 직접 비교|로고 PNG 289자, 배경 PNG 296자, WAV 290자, overrides·archive·ending JSON 284~290자, 작품 명세·스크립트 목차·Yarn 모두 일반 경로 읽기 실패 후 확장 경로로 성공|compare.log|
|기존 최종 게임 콘텐츠|Starter와 견본의 PNG 273자 두 건, 추가 사본의 PNG 346자와 overrides.json 285자 모두 경고 없이 로드 및 정상 종료|results-final.log, final-A.log, final-B.log, final-deep.log|
|실제 Studio Player|대화창 PNG 273자 및 별도 작품의 명세 291자. 실제 장면 응답에서 정상 적용, 의도적으로 손상한 PNG 거부, 복구와 원복, 편집·seek 확인|full/studio.reports.json, full/deep-studio.reports.json|
|실제 배포 Player|PNG 351자 프로젝트의 manifest, script, UI 설정과 타이틀 로드 후 종료 0|full/distribution.log|
|Unity EditMode|77/77. 긴 경로의 PNG 변경·누락, 배경·로고 Sprite, WAV AudioClip, 감상·엔딩 데이터 포함|final-EditMode.xml|
|.NET 및 통신|PlayerRuntime 137/137, SaveLifecycle 25/25, LauncherInterop 268자 그림 포함 TCP 응답 10건 통과|player-tests.log, save-tests.log, interop-extended.log|
|공통 검사|Test-R03 정상 8, 거부 10, 충돌 3, 지시서 10. 소스·패키지 검사 통과|check.log, final-build.log 및 별도 ZIP 검증|

### 재현과 전달

이미 빌드한 패키지에서는 아래 마지막 명령의 입력을 `Builds/Long/final`로 지정한다. 작업 폴더는 새 경로를 사용한다.

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe'
python -B -X utf8 scripts/build-windows.py --unity $unity --output Builds/Long/rebuild
python -B -X utf8 scripts/test-long-paths.py Builds/Long/rebuild Builds/Long/recheck
```

- Launcher 전달 폴더는 `Builds/Long/final/templates/ked-template-classic/0.7.2/`이다. ZIP `ked-template-classic-v0.7.2-win-x64.zip`의 SHA-256은 `6B5C39DF47B6DA4198ED94BA32546EAB2019D9E09CDC27DAEB2F71476F60E0D4`, ked-template.json은 `AE5A2D6F0422FF1DA221B104075FF269A0AC34641E3AEFE240CE6EEBFF49154B`이다. 기존 버전 번호를 유지하므로 지문으로 구별한다.
- 빌드 시 Unity와 두 사본의 실행 검사가 모두 끝나고 결과 폴더가 생성된 뒤 임시 UnityCrashHandler64.exe 정리에서 WinError 5로 래퍼가 1을 반환했다. 임시 폴더 정리를 재시도해 완료했다. 별도로 release.json의 크기·지문, 매니페스트, 공통 DLL과 선언, ZIP 233개 항목을 검증하고 해당 Player로 위 로딩 시험을 실행했다.
- 이번 검증은 Classic 파일 읽기와 실제 Player에 한정했다. 기존 게임 ZIP 내부의 실행 파일을 바꾸지 않았고 Launcher에서 게임 ZIP을 다시 배포하지 않았다. UNC는 경로 변환만 검사했다. 최초 명세부터 확장 경로로 재시도한 깊은 Studio 작품에서 별도 Story Tools 실시간 미리보기 탐색은 미검증이다. Runtime과 Tools가 탐색 키를 계산할 때 확장 접두사 유무에 따라 서로 다른 해시를 만들 수 있어 공통 경로 표기를 확인해야 한다.

## 최종 통합 재검증 · 2026-12-27

**조건부 통과.** 신규 설치, 첫 편집과 재합성, Workbench 재연결, 최종 ZIP 생성과 실행, 저장 및 복원을 확인했다. 창 상태를 조회한 플레이 세션 종료와 긴 경로의 대화창 그림 읽기는 실패했다. 앞선 2차 보고의 최초 합성·실물 배포 미확인 항목은 아래 결과로 갱신한다.

### 입력과 격리

Classic dev `78c4d64`, Launcher `102b422`, Director 의존성 수정 `428d8c61` 기준이다. Windows x64, .NET 10에서 Classic 저장소의 새 `Builds/RF/` 아래에 피드, 설치 폴더, 단일 파일 추출 캐시와 임시 작품을 만들었다. 기존 설치 템플릿과 이전에 수정했던 Director 폴더는 사용하지 않았다. 공통 DLL, deps.json, 제품 코드와 배포 ZIP은 변경하지 않았다.

|입력|SHA-256|
|---|---|
|Classic `Builds/R03-exit/fix/templates/ked-template-classic/0.7.2/ked-template-classic-v0.7.2-win-x64.zip`|2AEA1CE0020F05700627CDD71C6913798A2257FFEA0960183598E0A874E8CB9C|
|신규 설치 ked-template.json|BAAE299D706B52B70502C80B6B25D1591E3930112DD25994A1AEA652ADC33095|
|Workbench에서 실행한 Director 원본 `../ked-story-director/artifacts/StoryDirector-win-x64.zip`|78208418ADC86419AFB8F7D38DD40406998ED151AAEA117C9EFA08D24929B218|
|편집 API 시험에 사용한 동일 수정판의 폴더형 원본 `../ked-story-director/artifacts/R03-deps-e9f2d45b/R03-Director.zip`|6329B322B05F22F429B8180ED4A7D9E82A79152768AA7423317764E79A310F99|
|Workbench `../ked-workbench/artifacts/R03/KedWorkbench-win-x64.zip`|7CC3393BC167045F20AAB1297F13CD53493740A4C433B5DE739A805660633A4F|

Director 단일 파일 ZIP의 네 파일을 그대로 풀고 Launcher용 release.json은 Director 저장소에서 가져왔다. 실행 전후 네 파일을 ZIP과 바이트 단위로 비교했다. StoryDirector.exe의 SHA-256은 `F9160FDDB542580F42D14BDB54E3822DAD73F11BDB21262B386FAFD0491B399A`이다. 실행 폴더에 별도 DLL이나 deps.json을 추가하지 않았다.

### 결과와 근거

|항목|명령 및 입력|기대 결과|실제 결과와 근거|판정|
|---|---|---|---|---|
|신규 설치|LauncherSession.AddTemplateAsync, 분리한 로컬 피드|수정본만 설치|매니페스트 일치, 템플릿 제거 후 RestoreBundledAsync로 복구 성공|통과|
|최초 편집·재합성|Starter, sample-project와 실제 StCli, DirectorSave, st.exe|생성 직후 합성 기록과 Yarn 일치, 편집 전파|각 1개 초기 Yarn 지문 일치. 첫 staging 변경을 바로 합성했고 외부 변경 덮어쓰기는 거부했다. 원고 편집 후 다시 열어 원고·재생본·ZIP의 프로젝트별 표식을 확인했다. 합성 기록을 수동으로 만들거나 기존 Yarn을 옮기지 않았다.|통과|
|Workbench 재연결|RemoteWorkbenchTests, 편집기 우선·게임 우선|작품 창과 동일 Workbench PID 복원|실제 Director 창 제목과 응답, 편집 중 닫기 거부, Player 유지 및 Launcher 세션 재생성 후 동일 PID 확인. wb.log 2/2|통과|
|최종 게임 ZIP|Launcher ExportDistribution, KedStart|원본 경로·그림과 편집본 유지, 게임 실행|각 4개 에피소드, 17줄. 여백 112/175, 서로 다른 PNG 지문, 동명 배경 두 개, 음원과 초상 원본 대조. 두 ZIP에 각각 공통 DLL 한 개, 제작용 story와 .ked 없음. 짧은 경로 해제본의 전체 파일을 ZIP과 다시 비교했다.|통과|
|게임 저장·복원|Starter 최종 ZIP의 새 프로젝트.exe|편집한 대사 표시 및 저장 지점 복원|첫 대사의 검증 표식 확인. 두 번째 줄 sf01_002에서 종료 후 같은 ZIP을 다른 위치에 풀어 이어하기로 복원했다. F6 저장 후 셋째 줄까지 진행하고 F8로 둘째 줄을 복원했다. play2.log.unity에 새 회차 f5255d9218b14b0bb3b356c2e5ccc3e4 기록. 자동 저장 보류 없음.|통과|
|종료|KedStart와 자식 Player를 각각 대기|각각 코드 0|창 조회 없이 두 ZIP의 긴 경로와 짧은 경로 실행 4/4 정상 종료. 화면을 조회한 Starter 플레이 2건은 모두 Unity 접근 위반|조건부|
|대화창 그림|동일 ZIP을 두 위치에 해제|양쪽에서 이미지 로드|PNG 절대 경로 273자일 때 두 건 모두 읽기 경고. 189자일 때 두 건 모두 경고 없음|긴 경로 실패|

### 산출물 및 재현

로컬 시험 기준은 `Builds/RF/`다. 게임 ZIP은 `artifacts/L09-b02e29e404164156b7604e8e1699467f/` 아래에 있다. 배포·릴리스하지 않았다.

|입력|파일|바이트|SHA-256|
|---|---|---:|---|
|Starter|새 프로젝트.zip|98,659,257|6241C7AA8AA02EA806C9EA094BB5AE044076B2C774C1C8315205D95E7E4D31AB|
|sample-project|견본 사본.zip|99,186,808|D817CD8700F1665304A78A3C455A4FAC7350FCE186995CA6582B85A91A52DCA8|

1. 로컬 `test/Program.cs`는 Launcher의 tests/L09.Integration에서 Classic만 선택하고 입력 위치와 자식 종료 판정을 조정한 시험 사본이다. 초기 시도의 관찰 코드에서 다른 프로세스가 실행한 Player 종료값 조회가 실패했다. 종료 전 SafeHandle을 확보한 뒤 새 설치로 다시 시작했다. `dotnet test/bin/Release/net10.0/L09.Integration.dll --player --keep` 결과는 integration.log에 있다.
2. 위 시험의 신규 설치 launcher를 KWB_TEST_BUNDLE로, 원본 Workbench의 KedWorkbench.exe를 KWB_TEST_EXE로, ked-template-classic을 KWB_TEST_TEMPLATE로 지정하고 `dotnet vstest ../../../ked-launcher/tests/Kl.App.Tests/bin/Release/net10.0/Kl.App.Tests.dll --TestCaseFilter:FullyQualifiedName~RemoteWorkbenchTests`를 실행했다. Launcher는 헤드리스였다. 편집은 실제 모듈과 CLI로 수행했고 재연결은 같은 설치본에서 별도로 생성한 작품으로 확인했다.
3. 두 게임 ZIP을 각각 A와 B에 풀고 작품명 실행 파일로 시작했다. A.log, B.log, short.log에서 KED_TITLE_READY와 종료값을 확인했다. 저장·복원은 A에 해당하는 Starter 게임에서만 직접 조작했다. 창 조회를 동반한 플레이의 종료 문제와 긴 경로 재현 조건은 [종료 조사 보고서](L09-R03-4-EXIT.ko.md)를 참조한다.

## 이전 2차 검증 기록


[Player 종료 및 저장 후속 조사](L09-R03-4-EXIT.ko.md)에서 종료 오류 대조 실험과 별도 수정본 지문을 확인할 수 있다.

- ked-template-classic · dev · 기준 `114a33ba84d4319ab38d96236b945af9ffcd5b68` · 시작 시 기존 변경 없음
- 구현 커밋 `0561fa9b7ac3eab3ed3ae1a55101b5ad557be9e9` — feat(classic): adopt R03 asset keys and validate template dependencies
- Windows x64, Unity 6000.3.16f1, .NET 8 테스트 대상, PowerShell 7.6.9, Python 3, 실제 `../ked-story-tools/artifacts/R03/cli/st.exe`
- CLI, Runtime 및 패키지의 Ked.AssetKeys.dll SHA-256은 `DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38`이다. Unity는 UPM Runtime의 DLL 한 개만 사용한다.
- 입력은 여름 주파수(`summer-project`), 모래 시장(`sample-project`), 공통 `fixtures/keys.json`이다. 패키지의 Starter와 sample-project는 공통 생성기 규칙에 따라 모두 여름 주파수다. 모래 시장은 별도로 합성과 자료 검사를 했다.

|항목|명령 및 입력|기대 결과|실제 결과와 근거|판정|
|---|---|---|---|---|
|기존 빌드와 테스트|아래 .NET, Unity EditMode, Windows 빌드|회귀 없음|PlayerRuntime 136/136, SaveLifecycle 25/25, EditMode 76/76. Windows 패키지 생성 및 두 사본의 studioHome, distributionHome, 잘못된 요청 거부 확인. `Builds/R03`의 player-tests.log, save-tests.log, EditMode.xml, qa 참조|통과|
|공통 검사|Test-R03.ps1 및 build-windows.py --check|공통 DLL 및 자료 유효|정상 8, 거부 10, 충돌 3, 작업 10. 여름 선언 6/파일 8, 모래 선언 1/파일 143, sprite 프레임 11개. 실제 st assets 사용 8/236건|통과|
|해당 저장소 작업 조건|test-r03-capture.py, 두 사본|첫 대사, 음악, 수동 저장·로드와 이어하기|첫 화면과 shore 로드, sf01_005 복원, 두 엔딩 및 앨범 확인. `Starter-screens`, `sample-project-screens`의 first.png, resumed.png, passed.txt 참조|통과, 아래 경고 참조|
|오류와 복구|test-r03-player.py prepare|잘못된 참조 차단과 수정 후 재검사|오래된 지문, audio/summer, night/room 누락, 1과 01 충돌, 선언 누락·중복, 기본 red/heart가 있으나 한글/heart 프레임이 없는 경우 거부. 복구 후 통과. case2.log 및 case2/usage.json 참조|통과|
|실제 연동 및 ZIP|실제 st compose, st assets, Player 및 로컬 ZIP|같은 파일명 구분, 원본 보존|압축 전후 별도 Studio 사본에서 sf01_001은 school/room, sf01_002는 night/room, BGM은 summer였다. case2/before.json, after.json, original.json 참조. 실제 배포 모드에서도 두 화면을 확인하고 재실행 후 두 번째 대사와 야간 배경 복원|로컬 통과, Launcher 통합 대기|

## 인계

### 구현 범위

- `scripts/setup-local-packages.sh`에서 Presentation Runtime을 `4bbda59df2101f92cc8ab271a789d8c731171f40`으로 고정했다. ClassicBootstrap.Project의 UseFolder 및 Rescan 연결은 유지했다. tests/Directory.Build.props는 동일 DLL을 직접 참조한다.
- `Assets/Classic/UI`의 타이틀·설정·앨범·음악·음성·엔딩 및 편집기 미리보기에서 종류별 Runtime 조회를 사용한다. title 로고, music 표지와 game/ui 전용 자료는 파일 경로로 유지한다.
- 두 원본의 game/template-assets.json에 코드 및 UI가 사용하는 작품 자료를 선언했다. 여름은 Background 4개와 Audio 2개, 모래는 Background 1개다. staging과 합성 Yarn 각 5개에서 구형 오디오 참조 11곳을 교체하고 합성 기록을 갱신했다. 원고와 리소스 원본을 보존했다.
- `scripts/classic_assets.py`, `Test-ClassicAssets.ps1`에서 선언, st-assets/3 지문, 실제 경로, 이모지 rigs의 sprite 및 sprite 트랙 keys[].s를 검사한다. build-windows.py와 ge07.py에 ZIP 검사를 연결했다. 빌드 후 추가한 검사 단계는 동일 산출물에 별도로 실행했다.

### 재현

저장소 루트에서 형제 저장소와 CLI를 준비하고 새 출력 폴더로 실행한다. 기존 결과는 `Builds/R03`에 남겼다. 새 빌드 및 QA 실행은 Unity 편집기를 닫은 상태에서 각각 종료까지 기다린다.

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe'
$out = "$PWD/Builds/R03-new"
New-Item -ItemType Directory -Path $out
pwsh -NoProfile -File ../ked-launcher/docs/R03/Test-R03.ps1 -Dll ../ked-presentation-runtime/Assets/Ked.Presentation/Core/Ked.AssetKeys.dll
dotnet test tests/PlayerRuntime -c Release
dotnet run --project tests/SaveLifecycle -c Release
& $unity -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -assemblyNames Assembly-CSharp-Editor -testResults "$out/EditMode.xml" -logFile "$out/EditMode.log" | Out-Null
python -B -X utf8 scripts/build-windows.py --check --output $out
python -B -X utf8 scripts/build-windows.py --unity $unity --output $out
python -B -X utf8 scripts/test-r03-capture.py $out --unity $unity
python -B -X utf8 scripts/test-r03-player.py prepare $out "$out/case2"
python -B -X utf8 scripts/test-r03-player.py play $out "$out/case2"
```

### 전달 파일과 제한

`Builds/R03/templates/ked-template-classic/0.7.2/` 아래의 로컬 검증본이다. 버전은 유지했다. 이전 동일 버전과 지문으로 구분한다. 푸시·릴리스는 하지 않았다.

|파일|SHA-256|
|---|---|
|ked-template-classic-v0.7.2-win-x64.zip|38f8ad388ebf73e04d813b2b03d8f43b8f9ede3e80e903dab172a88b5a1503ab|
|template/ked-template.json|f904eca774fe7d51c270b201f2129e4ed311bcdc5f5aa11df9cdc96cd2230d6f|
|template/Player/KedPlayer.exe|d3db57b9b88a2d8fedd1621461ddd7b29ed18001efd29a93ef9f31d4e8a483cd|

- Launcher·Story Tools에서 최초 합성 기록 초기화를 확인해야 한다. 패키지에는 숨김 합성 기록이 없어 생성 직후 staging을 수정한 사본에서 st compose가 기존 Yarn 덮어쓰기를 거부했다(case1.log). case2에서는 시험 사본의 기존 Yarn을 packaged.yarn으로 보관하고 새로 합성했다. 제품의 보호 동작은 유지했다.
- Launcher·Workbench 3차 연동, LauncherInterop 및 KedStart 최종 배포는 이번 Classic 단독 검증에서 실행하지 않았다. case2/player.zip은 검증용으로 직접 묶었다. 통신 상대는 시험 스크립트이며 화면 응답은 실제 Player가 보냈다. 인물은 mina/a/01 키 해석만 확인했고 인물 표시와 이모지 애니메이션 렌더링은 검증하지 않았다. 음악은 로드와 장면 상태 기준이다.
- Classic·Runtime 후속 확인이 필요하다. 최초 QA는 두 사본 모두 종료 검사까지 통과했으나 sample-project-capture.log에 복원 뒤 자동 저장 보류가 두 번 기록됐다. 새 사본 재검증 두 번은 해당 경고 없이 epilogue와 passed.txt까지 도달했지만 프로세스가 0으로 종료되지 않아 공통 검사에서 실패했다(retry.log, repeat.log와 각 screens 폴더). 수동 배포본 종료 명령도 코드 1을 반환했다. 로그는 Shutdown까지 남았으며 종료 원인은 확인되지 않았다. 기존 ExtraPanel·EpisodeEnd 바인딩 경고도 남아 있다.
- 최초 보고서 커밋은 `c61e9fda535034d52464ecbd98f0337036de47a6`이다.
