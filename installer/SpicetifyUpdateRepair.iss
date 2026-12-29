; Inno Setup 6 script for "Spicetify Update & Repair"
; Build with scripts\build-release.ps1 (passes /DAppVersion, /DAppPublisher, /DRepoUrl)
; or directly:  ISCC.exe installer\SpicetifyUpdateRepair.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef AppPublisher
  #define AppPublisher "QXYRXN"
#endif
#ifndef RepoUrl
  #define RepoUrl "https://github.com/"
#endif

#define AppName "Spicetify Update & Repair"
#define AppExeName "SpicetifyManager.exe"
#define AppVersion4 AppVersion + ".0"

[Setup]
; Unique App ID (do not change – used for updates/uninstallation)
AppId={{8E4C2B6A-7F1D-4D3B-9C5A-2A6F0E9D4B71}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
VersionInfoVersion={#AppVersion4}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
DefaultDirName={autopf}\{#AppName}
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=Spicetify-Update-Repair-Setup-{#AppVersion}
SetupIconFile=..\src\SpicetifyManager\app.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\LICENSE
ShowLanguageDialog=no
CloseApplications=no
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce

[Files]
Source: "..\dist\app\SpicetifyManager.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#AppExeName}"
Name: "{autoprograms}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"; IconFilename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[CustomMessages]
english.RemoveUserData=Do you also want to delete settings, logs and error reports?%n%n%1

[Code]
function KillSpicetifyManager(): Boolean;
var
  ResultCode: Integer;
begin
  { The app lives in the tray and does not close gracefully – terminate it. }
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM SpicetifyManager.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(700);
  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  KillSpicetifyManager();
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    KillSpicetifyManager();
    Exec(ExpandConstant('{sys}\reg.exe'),
      'delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v SpicetifyManager /f',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    DataDir := ExpandConstant('{localappdata}\SpicetifyManager');
    { With a silent uninstall the data is always kept. }
    if DirExists(DataDir) and (not UninstallSilent) then
    begin
      if SuppressibleMsgBox(
        FmtMessage(CustomMessage('RemoveUserData'), [DataDir]),
        mbConfirmation, MB_YESNO, IDNO) = IDYES then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
