; Inno Setup 6.4+ or 7 script for PeritumAI Policy. Build it with build\publish-release.ps1, which passes
; /DAppVersion=<x.y.z> and /DPublishDir=<folder with the published app, including content\>.
; Per-user install: no administrator rights, files go to %LOCALAPPDATA%\Programs\PeritumAI Policy.
; Company files and outputs live in Documents\PeritumAI Policy and are never touched by setup or uninstall.

#ifndef AppVersion
  #error Pass /DAppVersion=x.y.z
#endif
#ifndef PublishDir
  #error Pass /DPublishDir=<published app folder>
#endif

#define AppName "PeritumAI Policy"
#define AppExe "Peritum.Policy.App.exe"
#define AppPublisher "Danilo Stojković (PeritumAI)"
#define AppUrl "https://peritumai.com/policy"

[Setup]
; Never change AppId: Windows uses it to find the installed copy for updates and uninstall.
AppId={{AB0CF739-B2D9-43D6-ABC9-7223B46BF7DF}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://peritumai.com
AppSupportURL={#AppUrl}
AppUpdatesURL={#AppUrl}
AppCopyright=Copyright 2026 Danilo Stojković
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} setup
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile=..\LICENSE
InfoBeforeFile=..\DISCLAIMER.md
SetupIconFile=..\src\Peritum.Policy.App\PeritumAIPolicy.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
OutputDir=..\artifacts
OutputBaseFilename=PeritumAI-Policy-{#AppVersion}-setup-x64

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; An update replaces the whole content pack, so files removed from the pack do not linger.
Type: filesandordirs; Name: "{app}\content"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
