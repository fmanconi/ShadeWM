; ShadeWM installer (Inno Setup 6). Build it with installer\build.ps1.
#ifndef AppVersion
  #error Pass /DAppVersion=x.y.z (build.ps1 does it)
#endif

[Setup]
AppId={{7B1C4F0E-3C9A-4E57-9D2B-5A8E1F6C2D41}
AppName=ShadeWM
AppVersion={#AppVersion}
AppVerName=ShadeWM {#AppVersion}
AppPublisher=Federico Manconi
AppPublisherURL=https://github.com/fmanconi/ShadeWM
AppSupportURL=https://github.com/fmanconi/ShadeWM/issues
VersionInfoVersion={#AppVersion}
; per-user install: no administrator rights needed
PrivilegesRequired=lowest
DefaultDirName={autopf}\ShadeWM
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
LicenseFile=..\LICENSE
SetupIconFile=..\src\ShadeWM\Assets\ShadeWM.ico
UninstallDisplayIcon={app}\ShadeWM.exe
WizardStyle=modern
WizardImageFile=wizard.bmp
WizardSmallImageFile=wizard-small.bmp
Compression=lzma2/max
SolidCompression=yes
; the app is closed by the code below, so that it can put Windows settings back
CloseApplications=no
OutputDir=..\publish
OutputBaseFilename=ShadeWM-{#AppVersion}-setup

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"

[CustomMessages]
en.Autostart=Start ShadeWM with Windows
it.Autostart=Avvia ShadeWM con Windows
en.StillRunning=ShadeWM is still running. Right-click its icon near the clock, choose Exit, then try again.
it.StillRunning=ShadeWM è ancora acceso. Clic destro sull'icona vicino all'orologio, scegli Esci, poi riprova.

[Tasks]
; asked only on a fresh install: an update must not override what the user chose in the app
Name: "autostart"; Description: "{cm:Autostart}"; Check: IsFreshInstall
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\ShadeWM.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\ShadeWM"; Filename: "{app}\ShadeWM.exe"
Name: "{autodesktop}\ShadeWM"; Filename: "{app}\ShadeWM.exe"; Tasks: desktopicon

[Registry]
; same value the app writes from its own "Start with Windows" switch
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ShadeWM"; ValueData: """{app}\ShadeWM.exe"""; Tasks: autostart

; drop the start-up entry of the old HexWindows name
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "HexWindows"; Flags: deletevalue

[Run]
Filename: "{app}\ShadeWM.exe"; Description: "{cm:LaunchProgram,ShadeWM}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\ShadeWM.exe"; Parameters: "--cleanup"; Flags: waituntilterminated; RunOnceId: "Cleanup"

[Code]
function IsFreshInstall: Boolean;
begin
  Result := not FileExists(ExpandConstant('{app}\ShadeWM.exe'));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\ShadeWM.exe')) then
    Exec(ExpandConstant('{app}\ShadeWM.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  { a portable copy, or a version without --quit, has to be closed by hand }
  { up to v0.2.0 the app was called HexWindows }
  if CheckForMutexes('Local\ShadeWM.SingleInstance,Local\HexWindows.SingleInstance') then
    Result := CustomMessage('StillRunning');
end;
