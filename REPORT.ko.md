# L08 저장소별 완료 보고 · Classic

- ked-template-classic / dev / 기준 1fd0919bfe72bc43ac914cbbdc728f8ffc6f8747 / 공통 L08-4A~D 1.0
- Windows x64, Unity 6000.3.16f1, Python 3.12.14, PowerShell 7.6.9, .NET 8 및 10. 로컬 com.ked.presentation 0.1.0은 d8ec2101f272b71c027925a2d57bc63502f34681에서 검증했다.
- 9288514에서 summer-project와 sample-project의 원고, 목차, 챕터, 진행, Yarn, 출력 기록과 안내를 옮겼다. 두 폴더에서 영구 프로젝트 명세를 제거했다. 공통 패키저 규칙대로 여름 주파수가 Starter와 sample-project 양쪽에 들어간다. 저장소의 모래 시장은 회귀 검사 자료다.
- 715e4da에서 Assets/Classic/Scripts/Bootstrap/ClassicBootstrap*.cs, ProgressionHost/ProgressionLauncher.cs, Editor/{ClassicArchiveTests,PlayerPackager}.cs, UI/Runtime/Flow/KedUIFlow.{Title,Story,External,Capture}.cs, scripts/{ge07.py,setup-local-packages.sh,test-l08-player.py}, tests/{PlayerRuntime,SaveLifecycle,LauncherInterop}, README.md를 갱신했다. 전체 목록은 `git diff --name-status 1fd0919..715e4da`로 확인할 수 있다.
- 기존 stories/<name>, game/story/<name>, 별도 대상 바인딩, --story, --target-story, --target-id, --line, 인수 없는 견본 실행, 경로 기반 저장 폴백을 제거했다. git grep으로 실행 코드와 견본을 재검색했다. 남은 story는 단일 원고 디렉터리, 내부 시나리오 ID와 챕터 화면 명칭이다. Project Folder를 비운 Unity 에디터의 에셋 재생은 Windows 실행과 별개다.
- 게임 홈과 previewStart는 목차 순서와 독립적인 startChapterId를 사용한다. game/motions.json과 game/script/*.motions.json을 합치며 UI는 game/ui에서 읽는다. 미리보기 시작은 임시 저장소를 쓰고 홈에서 넘어간 미리보기는 실제 회차·앨범 기록을 차단한다.

아래 출력 경로는 저장소 기준이다. OUT은 `Builds/L08-final`, QA는 `Builds/L08-final/qa/ked-template-classic/0.7.2-20261225-160931`이다. 생성물은 로컬에만 있다.

| 검증 항목 | 입력·명령 및 환경 | 기대 결과 | 실제 결과와 증거 | 통과·실패·미실행·해당 없음 |
|---|---|---|---|---|
| 공통 자료 검사 | `pwsh -NoProfile -File ../ked-launcher/docs/L08/Test-L08.ps1` | CLI 17, 화면 9, 견본 4 | PASS L08-4C, 종료 0 | 통과 |
| 기존 빌드와 회귀 테스트 | `python scripts/build-windows.py --check --output Builds/L08-final` | 패키지·화면·원고 검사 | 4개 패키지, 화면 21, 오버레이 9, GUID 609, source OK | 통과 |
| 기존 빌드와 회귀 테스트 | `dotnet test tests/PlayerRuntime -c Release -p:NuGetAudit=false`, `dotnet run --project tests/SaveLifecycle -c Release -p:NuGetAudit=false` | 저장·복원, 백로그, 미리보기, TCP | 136/136, 25/25. Library/l08-dotnet2.log, Library/l08-save2.log. 로컬 연결 파일 쓰기 권한으로 재실행 | 통과 |
| 기존 빌드와 회귀 테스트 | Unity -batchmode -runTests -testPlatform EditMode -assemblyNames Assembly-CSharp-Editor | 앨범·엔딩 등 Classic 편집기 검사 | 최초 12건이 옛 견본 경로에서 실패해 수정했다. OUT/EditMode.xml 74/74, 종료 0 | 통과 |
| Windows Player 및 화면 | `python scripts/build-windows.py --output Builds/L08-final --unity "C:/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe" --capture` | Win64 빌드, 타이틀, UI, 슬롯, 복원, 백로그, 두 경로, 앨범, 후일담 | 일반·검수 Unity 종료 0. QA/screens/passed.txt, PNG 18장, capture.log. 104/36, 손상 PNG 거절·복구와 슬롯 지문 유지. ge07.verify_capture 재검사 통과 | 통과 |
| 빌드 임시 폴더 정리 | 위 명령 종료 처리 | 종료 0 | 패키지 확정 후 .stage-3lzwjbrh/probe/UnityCrashHandler64.exe 잠금으로 WinError 5, 명령 종료 1. 잠금 해제 후 해당 임시 폴더 정리. template_bundle.validate, ZIP 지문과 매니페스트 지문 재대조 통과 | 실패 후 수동 복구 |
| 담당 저장소의 새 계약 테스트 | TemplateLaunchTests, StudioDisplayTests | 실제 파서로 CLI 17·화면 9, 잘못된 세션과 중복 거절 | PlayerRuntime 결과에 포함. 공통 입력은 형제 L08 폴더가 있을 때 실행 | 통과 |
| 실물 classic | `python scripts/test-l08-player.py Builds/L08-final/templates/ked-template-classic/0.7.2/template Builds/L08-final/classic` | 한글·공백 임시 루트, 원고 없이 z_depart로 시작하고 a_arrive 직접 이동 | OUT/classic/classic.json 참조. demo_001 → demo_002, revision 2 → 4 | 통과 |
| 탐색 | demo_001, 600000µs | 해당 시각의 연출 | seek 응답 revision 6과 600000us 장면 재구성 확인. 공통 Runtime InlineCommandTrack.cs에서 shot_zoom을 지원하지 않아 건너뛰고 beat=in 부재도 경고했다. 줌 재현은 실패했다 | 시각 통과·줌 실패 |
| 손상·실패·복구 | 누락 Yarn, 중복 대사, 상위 경로, 변경 명세, 중복 요청, 배포에 미리보기 인수 | 진입 거부 및 원본 보존 | 실제 파서 거절, QA/*-rejected.log에서 KED_START_REJECTED 및 종료 2. 배포 전후 폴더 지문 동일 | 통과 |
| 다른 제품과 실물 연동 | 패키지 Starter와 sample-project 각각 studioHome, distributionHome | 홈에서 자동 회차 없음, 대화창 적용 및 편집 | QA/*-studioHome.reports.json의 sf01_004 방송실·shore, sf01_005 edit 1 applied, 700000/100000 탐색. 배포는 .ked 미생성 | 통과 |
| 배포 직접 재생 | OUT/release-test에 배포 명세, game, assets 및 GE03/all 확정 UI만 복사. 제작 환경 변수 제거 후 배포 Player에서 처음부터 클릭 | 독립 재생과 확정 대화창 | 여름 주파수 타이틀 및 방송실에서 서하의 “잠깐, 마이크 켜지 마. 방금 저 라디오에서 네 목소리가 들렸어.”와 적용된 대화창 확인. OUT/release-test.log | 통과 |
| Launcher 연결 | `dotnet run --project tests/LauncherInterop -c Release -p:Launcher=Library/l08-launcher`에 해당하는 절대 경로로 Kl.Core 사본 사용 | StudioConnection과 ReadingChannel 왕복 | b24ec7568fdac662913d53116de077d3c561122f의 ReadingChannel이 첫 응답을 거부함. Library/l08-interop.log | 실패 |
| 통합 배포 | Launcher TemplateCheck, KedStart, 별도 PC, 재배포·복제 후 슬롯 비교 | 전체 배포 검증 | 3차 Launcher 통합 대상. 이번 배포 검사는 같은 PC에서 Player 직접 실행 | 미실행 |

## 인계 사항

- 최종 폴더는 `Builds/L08-final/templates/ked-template-classic/0.7.2/`이다. 초기 시험용 Builds/L08과 구분한다. 고정 버전 변경이나 릴리스·푸시는 하지 않았다.
- ZIP `ked-template-classic-v0.7.2-win-x64.zip` 77,118,079바이트, SHA-256 `3387b833addece8ce66729258c69bb442167a475858b0422025845cf5849976b`
- 작품에 고정할 template/ked-template.json의 SHA-256은 `50ddf498835c6209cb74e49631ef5c7dd1fc9ddb87222f60d917a24084337a88`이다. template/Player/KedPlayer.exe SHA-256은 `d3db57b9b88a2d8fedd1621461ddd7b29ed18001efd29a93ef9f31d4e8a483cd`이다.
- ked-template/2, ked-launch/2, win-x64, minimumLauncher 0.9.1, contentVersion/saveVersion/editVersion 각 1. studioHome, distributionHome, display, previewLine, seek, stand, replaceText, previewStart를 선언했다. 여름 주파수에는 독립 인물 자료가 없어 stand 실화면은 확인하지 않았다.
- Launcher는 ZIP 검증 후 Starter 또는 sample-project를 복사하고 새 projectId와 위 명세 지문을 발급한다. 같은 버전의 다른 지문으로 대체하지 않는다. 화면 수신은 기존 v/project/Story 및 preview 모드 대신 version/projectId와 previewLine, previewStart, seek 모드를 대조해야 한다. 실제 Launcher 갱신 후 tests/LauncherInterop의 요청 생성자도 함께 대조한다. Runtime에는 shot_zoom 시각 탐색과 임시 빌드 정리 재시도를 인계한다.
- 초기 실행 이후 새로 합성한 대사 ID를 같은 프로세스에서 요청하는 경우는 미검증이다. 공통 TemplateLaunch.Accept는 최초 ScriptIndex를 기준으로 확인한다. 기존 TMP 다섯 항목의 글자 연결 경고가 Player 로그에 있다.
- 기존 NotoSansKR-Bold/Medium SDF.asset 두 파일의 작업 전후 SHA-256이 동일하다. 커밋에 포함하지 않았다. 다른 저장소와 공통 자료는 수정하지 않았다.
