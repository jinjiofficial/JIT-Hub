# JIT HUB

**ONE HUB. EVERY JIT.**  
Discover. Install. Update.

JIT STUDIO의 Windows 10(19041 이상) 및 Windows 11 x64용 소프트웨어 관리자입니다. 현재 **1.0.0-validation.1**은 운영 서명이 없는 검증용 빌드입니다. 안정판은 발행하지 않았습니다.

[홈페이지](https://jinjiofficial.github.io/JIT-Hub/) · [릴리스](https://github.com/jinjiofficial/JIT-Hub/releases) · [진행 기록](PROGRESS.md) · [보안](SECURITY.md)

![실제 한국어 홈 화면](site/home-ko.png)

## 사용법

1. Setup 파일을 실행해 현재 사용자용으로 설치하거나 Portable ZIP 전체를 새 폴더에 풉니다. Windows 경고를 우회하지 마세요.
2. 시작 메뉴의 JIT HUB 또는 ZIP 루트의 `JIT.Hub.Updater.exe`를 실행하세요. 루트 프로그램은 보류 중인 복구가 있는지 확인하고 `app\JIT.Hub.exe`를 시작합니다.
3. 탐색에서 제품명 또는 설명을 검색하세요. 상세 화면에서 버전, 배포 파일, SHA-256과 변경 사항을 확인할 수 있습니다. 진행 상황은 다운로드에서 확인합니다.
4. 검증용 빌드에서는 미리 대조한 포터블 및 글꼴 패키지만 설치 승인 창이 열립니다. 미서명 설치 프로그램과 새 해시는 다운로드로 제한됩니다. 자동 업데이트 및 시작 프로그램 등록은 기본적으로 꺼져 있습니다.

## 확인한 공식 제품

|저장소|GitHub 안정 릴리스|실제 파일과 처리|라이선스|
|---|---|---|---|
|[JIT-Vault](https://github.com/jinjiofficial/JIT-Vault/releases/tag/v1.1.2)|1.1.2|JIT-VAULT.exe 단일 포터블|MIT|
|[JIT-Forge](https://github.com/jinjiofficial/JIT-Forge/releases/tag/v1.0.0)|1.0.0|JIT-Forge-1.0.0-win-x64-Setup.exe, Inno Setup. 현재 다운로드 전용|MIT|
|[JIT-NOTEPAD](https://github.com/jinjiofficial/JIT-NOTEPAD/releases/tag/v1.0.0)|1.0.0|JITNotepad.exe 포터블을 관리. 별도 JITNotepad-Setup.exe는 NSIS|MIT|
|[JIT-Pulse](https://github.com/jinjiofficial/JIT-Pulse/releases/tag/v1.0.0)|1.0.0|Windows 11 전용 JIT-Pulse-v1.0.0-win-x64.zip 전체. 단독 EXE는 사용하지 않음|MIT|
|[JIT-Sans](https://github.com/jinjiofficial/JIT-Sans/releases/tag/v0.1.0)|0.1.0|JIT-Sans-0.1.0.zip의 영문 TTF 6개. 내장 한글판은 별도|OFL-1.1|
|[JIT-Form](https://github.com/jinjiofficial/JIT-Form/releases/tag/v0.1.0)|0.1.0|jit-form-0.1.0.zip, 라이브러리와 문서|MIT|

공개 Releases와 저장소 설명, 트리, LICENSE 및 배포 스크립트를 대조했습니다. 나머지 공개 저장소에서 JIT 브랜드의 추가 Windows 제품 릴리스는 확인하지 못했습니다. 메인 브랜치의 [catalog.json](catalog/catalog.json)은 실행 파일 외부에서 관리하며 승인된 소유자의 저장소만 허용합니다.

## 개발 및 검증

Windows x64, .NET SDK 10, PowerShell 7.5 이상을 사용합니다. 새 작업 트리에서 실행합니다.

```powershell
dotnet build -c Release -warnaserror
dotnet run --project tests -c Release --no-build
dotnet run --project tests -c Release --no-build -- --live
dotnet run --project src/Hub -c Release
$compiler = ./scripts/compiler.ps1
./scripts/package.ps1 -Compiler $compiler
```

라이브 검사는 네트워크가 필요하며 릴리스가 변경되면 기존 핀과 다르다고 보고합니다. 패키징은 기존 build/layout, build/dist를 덮어쓰지 않습니다. 재빌드할 때 기존 산출물을 따로 보관하십시오. 테스트 전용 설치는 [검증 절차](docs/VALIDATION.md)를 따릅니다.

[설계](ARCHITECTURE.md) · [업데이트](UPDATE_PROTOCOL.md) · [위협 모델](THREAT_MODEL.md) · [변경 기록](CHANGELOG.md)

JIT HUB 자체 코드는 별도 공개 라이선스가 정해지지 않았습니다. [글꼴](assets/fonts/OFL.txt)과 [JIT FORM](site/form/LICENSE)은 원본 라이선스를 따릅니다.

**BUILT WITH AI. INSPIRED BY HUMANITY.**
