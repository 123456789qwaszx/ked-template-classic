# KED Classic

Unity 6000.3.16f1 · .NET 8. Git Bash에서 아래 명령으로 개발용 작업 폴더를 준비합니다.

```bash
git clone --branch dev https://github.com/123456789qwaszx/ked-template-classic.git
cd ked-template-classic
bash scripts/setup-local-packages.sh
```

세 패키지는 같은 부모 폴더 아래에 둡니다. 스크립트는 새로 복제한 패키지를 지정된 커밋으로 맞춥니다. 기존 체크아웃은 수정하지 않으므로 버전 차이 경고가 뜨면 현재 작업부터 확인하세요. T02-02 ZIP의 패키지 폴더는 당시 버전의 스냅샷입니다. 새로 시작할 때는 별도 빈 폴더를 권장합니다.

로컬 패키지 경로와 잠금 파일은 `python3 ../ked-presentation-runtime/scripts/verify-template.py`로 검사할 수 있습니다.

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
