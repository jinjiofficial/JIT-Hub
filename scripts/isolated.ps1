param([string]$Setup='build\dist\TestSetup.exe')
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$target=Join-Path $pwd ("build\verify-"+[guid]::NewGuid().ToString("N"))
$exe=Join-Path $target 'app\JIT.Hub.exe'
$source=Join-Path $pwd "build\layout\app\JIT.Hub.exe"
foreach($pass in 'install','upgrade'){
 $p=Start-Process -FilePath $Setup -ArgumentList "/VERYSILENT /NORESTART /SUPPRESSMSGBOXES /NOICONS /DIR=""$target"" /LOG=""$target-$pass.log""" -WindowStyle Hidden -PassThru -Wait
 if($p.ExitCode -ne 0 -or (Get-FileHash $exe).Hash -ne (Get-FileHash $source).Hash){throw "Setup failed: $pass"}
 "PASS isolated $pass"
}
$p=Start-Process -FilePath $exe -ArgumentList '--capture --offline' -WindowStyle Hidden -PassThru -Wait
if($p.ExitCode -ne 0){throw 'Installed client failed'}
"PASS installed start"
$p=Start-Process -FilePath "$target\unins000.exe" -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -WindowStyle Hidden -PassThru -Wait
if($p.ExitCode -ne 0 -or (Test-Path $exe)){throw 'Removal failed'}
"PASS isolated removal"
