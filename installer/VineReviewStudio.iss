#ifndef AppVersion
#define AppVersion "0.4.0"
#endif
[Setup]
AppId={{B76A8770-5B19-4B6B-97D4-35A234D43C22}
AppName=Vine Review Studio
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Vine Review Studio
VersionInfoProductVersion={#AppVersion}
SetupIconFile=..\Assets\AppIcon.ico
UninstallDisplayIcon={app}\VineReviewStudio.exe
DefaultDirName={localappdata}\Programs\Vine Review Studio
DefaultGroupName=Vine Review Studio
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=VineReviewStudio-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\Vine Review Studio"; Filename: "{app}\VineReviewStudio.exe"
[Run]
Filename: "{app}\VineReviewStudio.exe"; Description: "Launch Vine Review Studio"; Flags: nowait postinstall skipifsilent
[Code]
const
  WebView2Client = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function HasWebView2At(const RootKey: Integer; const SubKey: String): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(RootKey, SubKey, 'pv', Version) and
    (Version <> '') and (Version <> '0.0.0.0');
end;

function HasWebView2Runtime: Boolean;
begin
  Result := HasWebView2At(HKLM32,
      'Software\Microsoft\EdgeUpdate\Clients\' + WebView2Client) or
    HasWebView2At(HKCU,
      'Software\Microsoft\EdgeUpdate\Clients\' + WebView2Client);
end;

function InitializeSetup: Boolean;
begin
  Result := True;
  if (not HasWebView2Runtime) and (not WizardSilent) then
    Result := MsgBox(
      'The Microsoft Edge WebView2 Evergreen Runtime was not detected. It is required for the Amazon browser workspace.' + #13#10 + #13#10 +
      'Install it from https://developer.microsoft.com/microsoft-edge/webview2/ and rerun setup, or continue and install it later.' + #13#10 + #13#10 +
      'Continue installing Vine Review Studio?',
      mbConfirmation, MB_YESNO) = IDYES;
end;
