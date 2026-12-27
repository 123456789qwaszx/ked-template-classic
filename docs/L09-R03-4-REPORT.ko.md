# L09-R03-4 Classic 2차 검증 결과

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
