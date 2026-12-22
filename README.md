# KED Classic

Unity 6000.3.16f1. 독립 실행을 검증하기 위한 첫 이관본이다. 패키지의 원본은 Presentation 작업 브랜치 276fe67이다. 기존 씬, 프리팹, UI, 저장과 Studio 요청 처리, 샘플 프로젝트, 튜닝 및 출시용 설정을 유지했다.

압축본은 형제 패키지 세 개가 포함되어 있다. 단독으로 클론했다면 Git Bash에서 `bash scripts/setup-local-packages.sh`를 먼저 실행한다. Unity Hub에서 이 폴더를 추가하고 `Assets/Samples/Scenes/PresentationSample.unity`를 연다. 기본 프로젝트는 `sample-project`다.

## 첫 검증

1. Console에서 컴파일 및 누락된 스크립트 오류를 확인한다. 빌드 목록의 기본 씬과 런타임 프리셋도 확인한다.
2. 타이틀에서 이야기를 열고 챕터 선택 시 한 회차가 생성되는지 확인한다. 마지막 장면 저장 후 끝 카드가 한 번 열려야 한다.
3. 중간 선택 직후 저장 및 재개, 롤백, 확정된 과거 장면에서 회차 분기를 확인한다.
4. Studio에서 줄 미리보기 시 게임 저장이 변경되지 않는지 확인한다. Windows 빌드에서 동일 경로를 반복한다.

Windows 플레이어와 Unity 임포트는 아직 미검증이다. 기존 KedPlayer 이름과 release.json의 도구 식별자를 유지했으므로 런처의 독립 템플릿 배포 규격을 정하기 전에는 별도 제품으로 게시하지 않는다.
