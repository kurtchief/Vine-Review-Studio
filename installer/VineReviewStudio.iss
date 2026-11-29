#ifndef AppVersion
#define AppVersion "0.1.0"
#endif
[Setup]
AppId={{B76A8770-5B19-4B6B-97D4-35A234D43C22}
AppName=Vine Review Studio
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\Vine Review Studio
DefaultGroupName=Vine Review Studio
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
