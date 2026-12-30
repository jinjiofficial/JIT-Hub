# 업데이트 프로토콜

## 확인과 다운로드

앱은 로컬 설정, 캐시, 카탈로그를 먼저 읽습니다. GitHub Releases API의 저장소당 최근 100개 항목에서 Draft와 허용하지 않은 Prerelease를 제거하고 SemVer로 정렬합니다. 304에서는 저장한 응답을 사용합니다. 네트워크 및 요청 한도 오류 시 캐시를 보존하고 최신 상태 판정을 보류합니다. 확인은 최대 세 개씩, 설치 큐는 한 번에 하나씩 처리합니다.

Idle → Checking → UpdateAvailable → Queued → Downloading → Verifying → AwaitingConfirmation → Installing → Validating → Completed. 대기열은 Paused, Cancelled, Failed를 구분합니다. 포터블 설치 중 실패하면 RollingBack으로 전환해 기존 등록 정보를 유지합니다. 설치 프로그램이 변경을 시작한 뒤 확인에 실패하면 RecoveryRequired입니다. 앱 내 진행 기록과 logs 폴더를 확인합니다.

## 제품 처리

- 포터블은 지정한 설치 경로의 제품별 폴더 아래에 스테이징합니다. 대상 실행 파일을 확인하고 새 버전 폴더로 이름을 바꿉니다. 등록 정보는 검증 후 원자적으로 교체합니다. 이전 버전과 복구 기록을 남깁니다. JIT NOTEPAD의 ini는 복사하며 VAULT 데이터 파일을 이동하지 않습니다. 이전 폴더는 공간을 차지할 수 있습니다.
- 설치형은 인증서 검증 후 대화형 실행하고 종료 코드 및 설치된 파일 버전을 확인합니다. 외부 제품의 제거는 Windows 앱 설정으로 연결합니다.
- 글꼴은 현재 사용자 Fonts와 HKCU에 등록합니다. 기존 사용자 설치는 덮어쓰지 않습니다. 이미 등록된 일부 굵기가 있으면 외부 설치로 감지할 수 있습니다. 관리자 권한의 시스템 전체 설치는 지원하지 않습니다.
- 라이브러리와 일반 아카이브는 다운로드, 문서와 외부 항목은 해당 저장소 열기를 제공합니다.

## 자체 업데이트

Hub 릴리스 자산 JIT-HUB-Portable-x64.zip과 manifest.json, manifest.sig를 사용합니다. 서명 대상은 manifest.json의 정확한 UTF-8 바이트입니다. repository, version(v 태그), files(파일명과 sha256:소문자 64자리의 매핑)가 필요합니다. 서명 파일은 Base64로 인코딩한 RSA-PSS SHA-256 서명입니다.

메인 앱이 확인을 받은 후 루트의 .hub-package와 .hub-job을 준비하고 별도 JIT.Hub.Updater.exe를 시작합니다. 에이전트는 패키지, 서명, 버전과 새 앱의 인증서를 다시 검증하고 기존 PID의 종료를 기다립니다. 임의 대상 경로를 명령행으로 받지 않습니다. app 폴더를 .hub-previous로 보존한 후 새 app을 배치하고 재실행하여 30초 안에 .hub-ready를 확인합니다. .hub-pending이 남고 ready가 없으면 루트 에이전트를 다시 실행해 이전 폴더를 복구합니다. 루트 에이전트 자체는 새 설치 프로그램으로 교체합니다.

기본 서명 키가 비어 있는 검증판은 이 흐름에 진입할 수 없습니다. 운영 전환 때는 신뢰 앵커가 포함된 최초 설치본이 필요합니다.
