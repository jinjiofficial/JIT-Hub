# 구현 구조

Windows 전용 배포, 사용자 글꼴, 레지스트리, WinTrust, UI Automation 및 기본 창 동작을 위해 .NET 10 LTS의 WPF를 선택했습니다. Avalonia도 검토했으나 타 운영체제 지원이 필요하지 않고 Windows Desktop 런타임에 포함된 기능으로 구현할 수 있었습니다. 실행 시 별도 브라우저나 WebView가 필요하지 않습니다.

|영역|구현 위치|책임|
|---|---|---|
|View|src/Hub/Shell.cs, Pages.cs, Preferences.cs|WindowChrome, 탐색, 키보드, 상태 표시, 화면 캡처|
|ViewModel|src/Hub/HubViewModel.cs|비동기 확인, 화면 상태 및 직렬 대기열. 변경 이벤트를 받아 화면 갱신|
|모델 및 저장|src/Core/Models.cs, Storage.cs|엄격한 JSON, BigInteger 기반 SemVer, 임시 파일과 교체|
|카탈로그 및 네트워크|src/Core/CatalogClient.cs, Downloads.cs|GitHub, ETag, 버전 채널, 스트리밍 및 범위 요청|
|보안|src/Core/Security.cs|출처와 고정 해시, RSA-PSS, 인증서, 경로 및 압축 검사|
|제품 처리|src/Core/Installation.cs|외부 설치 감지, 포터블 버전 전환, 설치 프로그램 및 사용자 글꼴|
|자체 업데이트|src/Core/SelfUpdate.cs, src/Updater|별도 루트 에이전트와 교체 복구|
|검증|tests, scripts/isolated.ps1|실행형 테스트, 분리된 테스트 제품, Inno 설치 검사|

## JIT FORM과 JIT Sans

[JIT FORM 원본](https://github.com/jinjiofficial/JIT-Form/tree/c50ac6164e7140aedaf655cc40e99c1a3382d605)에서 tokens.json, tokens.css, ui.css, motion.css와 18단위 아이콘 경로를 가져왔습니다. 홈페이지는 CSS의 상대 import 경로만 로컬 구조에 맞췄습니다. WPF 위젯은 실제 명암 팔레트, 216 사이드바, 36 타이틀바와 버튼, 6 및 12 반경을 반영합니다. 모션은 클릭 60, 호버 120, 선택과 진행률 180, 대화상자 300, 페이지 360ms입니다. 보간 곡선은 이동과 크기에 (.2,0,0,1)을 적용합니다. 시스템 동작 감소와 앱 설정을 우선합니다.

[JIT Sans 한글판](https://github.com/jinjiofficial/JIT-Sans/tree/5308723130df67b6594963772bdb055f1c919f37/docs/ko) 0.2.0 정적 TTF 6종을 원본 그대로 리소스에 내장했습니다. 웹은 원본 WOFF2 Regular와 Bold를 사용합니다. 워드마크 SVG는 원본 Bold 글리프의 윤곽입니다. JIT STUDIO 심벌 출처는 [공식 웹사이트 원본](https://github.com/jinjiofficial/jit-studio-site/blob/main/symbol.svg)입니다.

## 저장소

%LOCALAPPDATA%\JIT STUDIO\JIT HUB 아래 settings.json, installed-products.json, catalog-cache.json, release-cache/{id}.json, update-history.json, downloads, logs, recovery를 사용합니다. 설치 기록은 실행 파일 유무와 버전 리소스 또는 등록된 글꼴 실체를 다시 확인합니다. 제3자 계정, 텔레메트리, 상주 서비스가 없습니다. 다운로드 임시 캐시 정리는 .jit-와 64자리 해시로 구성된 .part 파일만 대상으로 합니다.
