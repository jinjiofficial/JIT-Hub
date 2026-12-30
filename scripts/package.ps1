param([string]$Compiler="ISCC.exe",[switch]$Production)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
function Invoke-Checked { param([string]$Tool,[string[]]$Options)
 & $Tool @Options
 if($LASTEXITCODE){throw "$Tool failed ($LASTEXITCODE)"}
}
$root=(Get-Location).Path
$dist="$root\build\dist"
$layout="$root\build\layout"
$version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
if($Production -and ($version -like '*validation*' -or !(Get-Content catalog/trust.json -Raw|ConvertFrom-Json).publicKey)){throw 'Production signing configuration required'}
foreach($d in $layout,$dist){
 if(Test-Path $d){throw "Use a clean build directory: $d"}
 New-Item -ItemType Directory $d|Out-Null
}
Invoke-Checked dotnet @('publish','src/Hub','-r','win-x64','--self-contained','-c','Release','-o',"$layout\app",'-p:DebugType=None')
Invoke-Checked dotnet @('publish','src/Updater','-r','win-x64','--self-contained','-c','Release','-o',"$layout",'-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=true','-p:DebugType=None')
Copy-Item assets/fonts/OFL.txt $layout
$runtime=Split-Path (Get-Command dotnet).Source
Copy-Item "$runtime\LICENSE.txt" "$layout\DOTNET-LICENSE.txt"
Copy-Item "$runtime\ThirdPartyNotices.txt" "$layout\DOTNET-ThirdPartyNotices.txt"
Copy-Item site/form/LICENSE "$layout\JIT-FORM-LICENSE.txt"
if(Test-Path LICENSE){Copy-Item LICENSE $layout}
if(Test-Path docs/PORTABLE.txt){Copy-Item docs/PORTABLE.txt $layout}
function Set-ReleaseSignature([string]$File){
 if(!$Production){return}
 $pin=(Get-Content catalog/trust.json -Raw|ConvertFrom-Json).certificateSha256
 $cert=Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object {$_.GetCertHashString('SHA256') -eq $pin}|Select-Object -First 1
 if(!$cert -or !$env:TIMESTAMP_URL){throw 'Signing certificate or timestamp server unavailable'}
 $sig=Set-AuthenticodeSignature -FilePath $File -Certificate $cert -TimestampServer $env:TIMESTAMP_URL -HashAlgorithm SHA256
 if($sig.Status -ne 'Valid'){throw 'Authenticode failed'}
}
Set-ReleaseSignature "$layout\app\JIT.Hub.exe"
Set-ReleaseSignature "$layout\JIT.Hub.Updater.exe"
Invoke-Checked $Compiler @('/Qp','installer\Hub.iss')
Set-ReleaseSignature "$dist\JIT-HUB-Setup-x64.exe"
[IO.Compression.ZipFile]::CreateFromDirectory($layout,"$dist\JIT-HUB-Portable-x64.zip")
$files=[ordered]@{}
$lines=foreach($item in Get-ChildItem $dist -File){
 $hash=(Get-FileHash $item.FullName).Hash.ToLowerInvariant()
 $files[$item.Name]="sha256:$hash"
 "$hash  $($item.Name)"
}
$manifest=[ordered]@{repository='jinjiofficial/JIT-Hub';version="v$version";files=$files}
$manifest|ConvertTo-Json|Set-Content "$dist\manifest.json" -Encoding utf8NoBOM
if($Production){
 $rsa=[Security.Cryptography.RSA]::Create()
 try{
  $rsa.ImportFromPem($env:MANIFEST_PEM)
  $bytes=[IO.File]::ReadAllBytes("$dist\manifest.json")
  $sig=$rsa.SignData($bytes,'SHA256',[Security.Cryptography.RSASignaturePadding]::Pss)
  $rsa.ImportFromPem((Get-Content catalog/trust.json -Raw|ConvertFrom-Json).publicKey)
  if(!$rsa.VerifyData($bytes,$sig,'SHA256',[Security.Cryptography.RSASignaturePadding]::Pss)){throw 'Manifest key mismatch'}
  [Convert]::ToBase64String($sig)|Set-Content "$dist\manifest.sig" -Encoding ascii
 }finally{$rsa.Dispose()}
}
$lines+="$( (Get-FileHash "$dist\manifest.json").Hash.ToLowerInvariant() )  manifest.json"
$lines|Set-Content "$dist\SHA256SUMS.txt" -Encoding ascii
Get-ChildItem $dist|Select-Object Name,Length
