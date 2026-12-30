#define AppVer "1.0.0-validation.1"
[Setup]
AppId={{4EDFCD55-90F3-49E1-8846-E6ECF9D9B37A}
AppName=JIT HUB
AppVersion={#AppVer}
AppPublisher=JIT STUDIO
AppPublisherURL=https://github.com/jinjiofficial/JIT-Hub
DefaultDirName={localappdata}\Programs\JIT HUB
DefaultGroupName=JIT HUB
PrivilegesRequired=lowest
DisableDirPage=no
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
OutputDir=..\build\dist
OutputBaseFilename=JIT-HUB-Setup-x64
SetupIconFile=..\assets\branding\Hub.ico
UninstallDisplayIcon={app}\app\JIT.Hub.exe
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
#ifdef Isolated
CreateUninstallRegKey=no
UsePreviousAppDir=no
#endif
[Languages]
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktop"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "..\build\layout\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifndef Isolated
[Icons]
Name: "{userprograms}\JIT HUB"; Filename: "{app}\JIT.Hub.Updater.exe"; IconFilename: "{app}\app\JIT.Hub.exe"
Name: "{userdesktop}\JIT HUB"; Filename: "{app}\JIT.Hub.Updater.exe"; IconFilename: "{app}\app\JIT.Hub.exe"; Tasks: desktop
[Run]
Filename: "{app}\JIT.Hub.Updater.exe"; Description: "{cm:LaunchProgram,JIT HUB}"; Flags: postinstall nowait skipifsilent
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "JIT HUB"; Flags: uninsdeletevalue
#endif
[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Previous: String;
begin
  Result := '';
  if GetVersionNumbersString(ExpandConstant('{app}\app\JIT.Hub.exe'), Previous) then
    if ComparePackedVersion(StrToVersion(Previous), StrToVersion('1.0.0.0')) > 0 then
      Result := 'A newer JIT HUB is installed.';
end;
