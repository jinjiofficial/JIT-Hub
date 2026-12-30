$ErrorActionPreference='Stop'
$tools=Join-Path ([IO.Path]::GetTempPath()) ("jit-compiler-"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tools|Out-Null
$zip=Join-Path $tools 'tools.zip'
Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg -OutFile $zip
if((Get-FileHash $zip).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'){throw 'Unexpected Inno compiler package'}
Expand-Archive -LiteralPath $zip -DestinationPath $tools -Force
Join-Path $tools 'tools\ISCC.exe'
