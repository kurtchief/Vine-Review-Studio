param([string]$Version='0.1.0',[string]$CertificateThumbprint='', [string]$SignTool='signtool.exe')
$ErrorActionPreference='Stop'
if($Version -notmatch '^\d+\.\d+\.\d+$'){throw 'Version must be major.minor.patch'}
Push-Location (Join-Path $PSScriptRoot '..')
try {
 dotnet publish VineReviewStudio.csproj -c Release -r win-x64 --self-contained true -p:Version=$Version -o publish
 if($LASTEXITCODE -ne 0){throw 'Publish failed'}
 function Sign-File($Path){
  if(!$CertificateThumbprint){return}
  & $SignTool sign /sha1 $CertificateThumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $Path
  if($LASTEXITCODE -ne 0){throw "Signing failed: $Path"}
  & $SignTool verify /pa $Path
  if($LASTEXITCODE -ne 0){throw "Signature verification failed: $Path"}
 }
 Sign-File (Resolve-Path 'publish/VineReviewStudio.exe')
 $iscc=Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
 if(!(Test-Path $iscc)){throw 'Install Inno Setup 6 first'}
 & $iscc "/DAppVersion=$Version" 'installer/VineReviewStudio.iss'
 if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
 $setup=Resolve-Path "dist/VineReviewStudio-Setup-$Version.exe"
 Sign-File $setup
 $hash=(Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
 Set-Content -Path "$setup.sha256" -Value $hash -Encoding ascii
}finally{Pop-Location}
