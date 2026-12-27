# L09-R03-4 Classic 종료 및 저장 후속 조사

## 최종 게임 ZIP 재검증 · 2026-12-27

[최종 통합 결과](L09-R03-4-REPORT.ko.md)의 두 게임 ZIP을 기존 설치 캐시와 분리해 실행했다. 아래 근거는 Classic의 `Builds/RF/` 기준이다.

- 창 조회 없이 KedStart로 실행하고 타이틀에서 닫은 Player는 최초 해제 위치에서 PID 16668 및 32376, 짧은 위치에서 PID 44980 및 3340이었다. 모두 Player 종료값 0, KedStart 종료값 0이었다(integration.log, short.log).
- 창 상태 조회를 사용한 Starter 게임에서는 편집 표식과 둘째 줄을 확인한 후 PID 49968이 종료값 -1073741819를 반환했다. 재시작한 PID 43788은 이어하기와 빠른 저장 및 복원까지 성공했다. 이 세션은 화면 확인 도구를 종료한 뒤 창 닫기를 요청했으나 종료값은 같았다. 두 실행 모두 Windows 이벤트 1000에서 12:10:48 및 12:12:33에 UnityPlayer.dll + 0xB1A751, 0xC0000005가 기록됐다(play1.log, play2.log 및 각 .unity 로그). 세션 도중 한 번이라도 창을 조회한 경우 종료 직전에 도구를 닫는 것만으로는 정상 종료를 보장할 수 없다.
- 기존 자동 저장 보류와 정적 번역 경고는 재현되지 않았다. 다만 이번에 저장과 복원을 직접 확인한 두 플레이 세션에서는 정상 종료까지 연속으로 통과하지 못했다.
- 새로 확인한 별도 문제로, 두 게임 모두 `artifacts/L09-b02e29e404164156b7604e8e1699467f/배포 확인 <프로젝트 ID>/Content/<배포 ID>/game/ui/images/<SHA-256>.png`에서 절대 경로 273자일 때 `[Dialogue] image · File is unavailable or access was denied`가 발생했다. 동일 ZIP의 A 및 B 해제본에서 절대 경로가 189자일 때 이 경고가 없었다. PNG 바이트와 overrides.json은 ZIP과 일치했다. Classic의 DialogueDesign.Read는 여러 파일 예외를 같은 문구로 통합하므로 정확한 예외 형식과 경계 길이는 미확정이다. Launcher는 짧은 해제 경로에서도 검증하고, Classic은 긴 경로에서 그림 읽기 단계를 별도 조사해야 한다. 지정된 검증 패키지는 변경하지 않았다.

기준은 dev `c61e9fda535034d52464ecbd98f0337036de47a6`이다. Windows x64, Unity 6000.3.16f1 Mono, D3D12에서 검사했다. 아래 시각은 시험 PC 현지 시각이다. 기존 패키지와 시험 로그는 보존했다. 새 증거의 기준 폴더는 `Builds/R03-exit/`이다.

## 결론

|현상|분류|판단 근거|
|---|---|---|
|자동 저장 보류|실제 쓰기 실패, 최초 원인 미확정|기존 sample-project-capture.log 70·74행에서 서로 다른 경로 진행 중 발생했다. 수동 불러오기와 이어하기는 이미 성공한 시점이었다.|
|후일담 뒤 비정상 종료|Unity 네이티브 종료 오류, 창 조회 환경에서 재현|기존 QA 2건과 빈 Unity 앱의 동일한 접근 위반을 Windows 응용 프로그램 이벤트 1000으로 확인했다.|
|수동 배포 종료 명령 1|명령 결과와 Player 종료값을 혼동할 수 있음|당시 두 번 모두 실제 접근 위반이 있었다. 셸의 1을 Player의 원시 코드로 볼 근거는 없다. 새 정상 실행은 창 닫기 요청 True, 셸 0, Player 0이다.|
|ExtraPanel 및 EpisodeEndPanel|Classic의 오래된 정적 번역 바인딩|코드가 문구를 지정하는 화면에서 유효하지 않은 CSV 키 5개를 제거했다. 정상 홈 4회와 전체 QA 두 사본에서 경고 0건이다.|

## 종료 원인과 재현

1. 기존 `Builds/R03/case2/distribution.log`와 `restart.log`의 마지막 기록은 각각 11:05:58, 11:08:15였다. 같은 배포 경로의 오류 이벤트는 11:05:58, 11:08:16에 있었다. 기존 QA retry와 repeat는 11:09:37, 11:11:06에 같은 오류가 났다. 네 건 모두 `UnityPlayer.dll + 0xB1A751`, 예외 `0xC0000005`다. Shutdown 로그와 passed.txt는 성공 종료를 보장하지 않는다.
2. 설치된 Unity의 `win64_player_nondevelopment_mono/UnityPlayer_Win64_player_mono_x64.pdb`를 Windows DbgHelp로 조회했다. 해당 주소는 `RuntimeStatic<PlatformAccessibilityManager,0>::StaticDestroy`에 속한다. 대조군과 기존 QA의 UnityPlayer.dll SHA-256은 모두 `61670283CE8B294320DF1694FD6FCCB5D2C81253C473102F2718FB01DCF4EBE8`이다.
3. Classic과 KED 패키지가 없는 별도 Unity 프로젝트에 카메라와 12초 후 `Application.Quit(0)`을 호출하는 MonoBehaviour만 두고 Windows x64로 빌드했다. `Empty/Assets/ExitCheck.cs`, `Empty/Assets/Editor/Make.cs`, `Control/Control.exe`가 로컬 대조군이다. 창 상태를 읽지 않은 일반 창 실행은 PID 28368, 종료 0이었다. 같은 앱을 다시 실행하고 실행 중 컴퓨터 사용 도구의 `sky.get_window_state`로 창을 한 번 읽었다. PID 20432의 직접 대기 결과는 3221225477(0xC0000005)이었다. 11:26:42 대조군과 11:26:45 함께 실행 중이던 수정본 QA가 같은 모듈과 오프셋에서 실패했다. 대조군은 control5.log와 control7.log, QA는 fix/Starter-capture.log에 기록했다.
4. 창 조회 도구 세션을 종료하고 같은 수정본 QA를 두 사본으로 재실행했다. epilogue.png, passed.txt, 종료 0을 모두 확인했다. **창 상태 조회와 종료 장애 사이에 재현 가능한 연관이 있다.** 어떤 접근성 호출이 어떤 순서로 오류를 유발하는지는 미확정이다. 접근성 기능을 끄거나 강제 종료로 우회하지 않았다.
5. 기존 시험용 player.zip을 distribution에 새로 풀었다. 숨김 창 실행에서는 CloseMainWindow가 False여서 해당 시험 프로세스만 정리하고 판정에서 제외했다. 일반 창 모드에서 distributionHome을 실행하고 12초 뒤 별도 PowerShell에서 해당 PID에 CloseMainWindow를 호출했다. 요청 True, 셸 0, PID 13128의 직접 대기값 0이었다(distribution/visible.log). 이전 수동 플레이와 달리 이번에는 타이틀에서 종료했다.

Launcher 검증 시 창 상태를 조회하는 도구를 분리한 실행과 함께 켠 실행을 구분한다. 접근성 도구가 필요한 환경에서도 충돌할 수 있으므로 해당 조건을 Unity 담당에게 인계한다. 종료는 PID별 WaitForExit와 ExitCode 또는 subprocess.wait()로 확인하고 이벤트 1000의 경로와 시각을 대조한다. 셸 종료값이나 완료 파일만으로 판정하지 않는다.

## 저장과 공통 Runtime 인계

- ClassicBootstrap은 LineDisplayed에 ActiveResumeSaveFlow.Update를 등록하고 WriteStatusChanged를 AutoSaveWarning에 전달한다. Presentation의 Update는 Progression의 SaveCoordinator.UpdateResumePoint 호출 중 I/O 또는 접근 예외가 나면 경고하고 다음 표시 줄에서 다시 시도한다. 동일 실패 상태에서는 반복 경고가 억제된다. 최초 경고 문구는 Win32 1175의 메시지와 일치하지만 원래 로그에는 경로와 예외 코드가 없다.
- 수정본 QA의 Ked.Progression.Save.dll을 Unity 설치본의 Mono로 실행했다. 로컬 LockCheck.cs에서 AtomicFile.WriteAllText를 100회 반복한 뒤 대상 파일을 FileShare.ReadWrite로 열어 삭제 공유를 막았다. File.Replace가 IOException을 던졌고 원래 값은 유지됐다. 핸들을 닫은 뒤 새 값이 저장됐다. 이 오류는 공유 위반 문구로 최초 경고와 다르다. 특정 외부 프로세스나 복원 로직을 원인으로 확정하지 않았다.
- 재현은 새 견본에서 수동 로드 → 타이틀 이어하기 → 첫 선택지 → 양쪽 엔딩 순이다. 실패 직후 종료하면 마지막 줄이 기록되지 않을 수 있다. 재발 시 Presentation에서 예외 형식과 HResult를, Progression의 LocalFileSaveStore 및 AtomicFile에서 교체 단계와 대상 파일명을 기록하고 다음 쓰기 성공 여부를 확인해야 한다. 공통 저장 계층은 이번 변경에서 수정하지 않았다.

## Classic 변경 및 검증

- ExtraPanel은 Present와 탭 갱신 코드에서 문구를 설정하고 EpisodeEndPanel은 Model과 KedButton.SetLabel을 사용한다. EndTitleReturnLabel은 프리팹 자식 이름이며 Refs에 없다. KedUITexts.csv의 ExtraTitle, ExtraTabText_0/1, EndResultHeading, EndTitleReturnLabel 행을 삭제했다.
- scripts/test-r03-capture.py는 새 결과 폴더를 지정할 수 있다. 공통 실행 검사가 실패해도 후일담과 완료 파일 도달 상태를 출력한다. 글자·자동 저장 경고를 실패로 처리하고 epilogue.png도 확인한다. 공통 프로세스 종료 검사는 유지한다.
- Test-R03.ps1 정상 8, 거부 10, 충돌 3, 작업 10 통과. Windows 새 빌드와 패키지 검사 통과. clean/Starter-capture.log 및 clean/sample-project-capture.log에서 저장·복원, 두 엔딩, 앨범과 후일담, 정상 종료를 확인했다. 두 로그 모두 글자·저장 보류 경고가 없다.
- 수정 전 QA도 새 시험 사본에서 창 조회 없이 정상 종료했다(baseline.log 및 baseline-screens/passed.txt). 기존 바인딩 경고 5건만 재현됐고 저장 보류는 없었다. CSV 변경과 종료 오류는 별개다.

새 빌드를 만들 때는 기존 결과와 겹치지 않는 경로를 쓴다. 이미 빌드한 fix에서 재실행할 때는 마지막 명령만 실행하고 매번 새 결과 경로를 지정한다.

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe'
python -B -X utf8 scripts/build-windows.py --unity $unity --output Builds/R03-exit/new
python -B -X utf8 scripts/test-r03-capture.py Builds/R03-exit/new --unity $unity
python -B -X utf8 scripts/test-r03-capture.py Builds/R03-exit/fix --results Builds/R03-exit/recheck
```

## Launcher 전달

기존 `Builds/R03/templates/ked-template-classic/0.7.2/`는 그대로 유지했다. ZIP SHA-256은 `38F8AD388EBF73E04D813B2B03D8F43B8F9EDE3E80E903DAB172A88B5A1503AB`, 매니페스트는 `F904ECA774FE7D51C270B201F2129E4ED311BCDC5F5AA11DF9CDC96CD2230D6F`이다.

바인딩 수정본은 `Builds/R03-exit/fix/templates/ked-template-classic/0.7.2/`에 있다. 두 패키지 모두 버전 0.7.2이므로 기존 설치 위치와 분리하고 매니페스트 지문을 확인한다. 이 수정본에도 Unity 종료 오류의 재현 조건이 적용된다.

|파일|SHA-256|
|---|---|
|ked-template-classic-v0.7.2-win-x64.zip|2AEA1CE0020F05700627CDD71C6913798A2257FFEA0960183598E0A874E8CB9C|
|template/ked-template.json|BAAE299D706B52B70502C80B6B25D1591E3930112DD25994A1AEA652ADC33095|
