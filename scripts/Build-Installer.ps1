param([string]$Version='0.4.0',[string]$CertificateThumbprint='', [string]$SignTool='signtool.exe',[switch]$SkipPublish)
$ErrorActionPreference='Stop'
if($Version -notmatch '^\d+\.\d+\.\d+$'){throw 'Version must be major.minor.patch'}
Push-Location (Join-Path $PSScriptRoot '..')
try {
 if(!$SkipPublish){
  dotnet publish VineReviewStudio.csproj -c Release -r win-x64 --self-contained true -p:Version=$Version -o publish
  if($LASTEXITCODE -ne 0){throw 'Publish failed'}
 }
 $app=Join-Path (Get-Location) 'publish/VineReviewStudio.exe'
 if(!(Test-Path $app)){throw 'Published app not found. Publish first or omit -SkipPublish.'}
 $builtVersion=(Get-Item $app).VersionInfo.FileVersion
 if($builtVersion -ne "$Version.0"){throw "Published app version $builtVersion does not match requested installer version $Version."}
 New-Item -ItemType Directory -Force -Path 'dist' | Out-Null
 function Sign-File($Path){
  if(!$CertificateThumbprint){return}
  & $SignTool sign /sha1 $CertificateThumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $Path
  if($LASTEXITCODE -ne 0){throw "Signing failed: $Path"}
  & $SignTool verify /pa $Path
  if($LASTEXITCODE -ne 0){throw "Signature verification failed: $Path"}
 }
 Sign-File (Resolve-Path $app)
 $isccCandidates=@()
 if(${env:ProgramFiles(x86)}){$isccCandidates+=Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'}
 if($env:ProgramFiles){$isccCandidates+=Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'}
 $iscc=$isccCandidates|Where-Object{Test-Path $_}|Select-Object -First 1
 if(!$iscc){throw 'Install Inno Setup 6 first'}
 & $iscc "/DAppVersion=$Version" 'installer/VineReviewStudio.iss'
 if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
 $setup=Resolve-Path "dist/VineReviewStudio-Setup-$Version.exe"
 Sign-File $setup
 $hash=(Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
 Set-Content -Path "$setup.sha256" -Value $hash -Encoding ascii -NoNewline
}finally{Pop-Location}
