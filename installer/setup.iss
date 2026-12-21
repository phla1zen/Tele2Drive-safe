#define Name "tele2drive-safe"
#ifndef Version
#define Version "2.1.2"
#endif
[Setup]
AppId={{F05746D6-0C7F-478B-8767-2285B2D4D7FA}
AppName={#Name}
AppVersion={#Version}
VersionInfoVersion={#Version}
AppPublisher=tele2drive-safe contributors
DefaultDirName={localappdata}\Programs\{#Name}
DefaultGroupName={#Name}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern dynamic
SetupIconFile=..\native\drive.ico
UninstallDisplayIcon={app}\{#Name}.exe
OutputDir=..\release
OutputBaseFilename={#Name}-Setup-{#Version}-x64
Compression=lzma2/fast
SolidCompression=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
AllowNoIcons=yes
CloseApplications=no
RestartApplications=no
ChangesAssociations=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"

[CustomMessages]
en.Driver=Download and run WinFsp 2.2 for the Explorer drive (administrator approval required)
uk.Driver=Завантажити та запустити WinFsp 2.2 для диска в Провіднику (потрібні права адміністратора)
en.Intro=Install tele2drive-safe for this Windows account. No Telegram credentials are needed during setup.%n%nBefore updating, wait for transfers to finish and exit the app from its tray menu. Keep your catalog and backups outside the installation folder.
uk.Intro=Встанови tele2drive-safe для поточного користувача Windows. Майстер не запитує дані Telegram.%n%nПеред оновленням дочекайся завершення передач і вийди з програми через меню значка в треї. Зберігай каталог і його копії поза папкою встановлення.
en.Guide=User guide
uk.Guide=Інструкція
en.DriverError=The app is installed. To mount a drive, finish installing WinFsp from https://winfsp.dev/rel/.
uk.DriverError=Програму встановлено. Для підключення диска заверши встановлення WinFsp із https://winfsp.dev/rel/.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
Name: "winfsp"; Description: "{cm:Driver}"; Check: NeedsDriver

[Files]
Source: "..\artifacts\app\{#Name}.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\Guide-*.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\licenses\ThirdParty.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "https://github.com/winfsp/winfsp/releases/download/v2.2/winfsp-2.2.26323.msi"; DestDir: "{tmp}"; DestName: "winfsp-2.2.26323.msi"; ExternalSize: 2220032; Hash: "36ce01f9eedbbe6842b7fb4bedc79d7d4f71983e8aceb6877b46a07b331c7e19"; Flags: external download ignoreversion deleteafterinstall; Tasks: winfsp; Check: NeedsDriver

[Icons]
Name: "{group}\{#Name}"; Filename: "{app}\{#Name}.exe"
Name: "{group}\{cm:Guide}"; Filename: "{app}\Guide-EN.txt"; Languages: en
Name: "{group}\{cm:Guide}"; Filename: "{app}\Guide-UA.txt"; Languages: uk
Name: "{userdesktop}\{#Name}"; Filename: "{app}\{#Name}.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\{#Name}.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: postinstall nowait skipifsilent

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var I: Integer;
begin
  Result := '';
  for I := 1 to 150 do begin
    if not CheckForMutexes('Tele2DriveSafeRunningF05746D6') then Exit;
    if ExpandConstant('{param:AUTOUPDATE|0}') <> '1' then Break;
    Sleep(100);
  end;
  if ActiveLanguage = 'uk' then
    Result := 'Вийди з tele2drive-safe через меню значка в треї та повтори.'
  else
    Result := 'Exit tele2drive-safe from its tray menu and try again.';
end;

procedure RemoveLegacyHelper(const FileName: String);
begin
  try
    if FileExists(FileName) and (CompareText(GetSHA256OfFile(FileName),
      'a85e45ea173c71fba29698c784a2af6173a3baafc522e67b409c3de6c4ad80c7') = 0) then
      DeleteFile(FileName);
  except
    Log('Legacy helper cleanup skipped');
  end;
end;

procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel2.Caption := CustomMessage('Intro') + #13#10#13#10 +
    'WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos' + #13#10 +
    'https://github.com/winfsp/winfsp';
end;

function NeedsDriver: Boolean;
var Dir: String;
begin
  Result := not WizardSilent;
  if RegQueryStringValue(HKLM32, 'SOFTWARE\WinFsp', 'InstallDir', Dir) or
     RegQueryStringValue(HKLM64, 'SOFTWARE\WinFsp', 'InstallDir', Dir) then
    if FileExists(AddBackslash(Dir) + 'bin\winfsp-x64.dll') and FileExists(AddBackslash(Dir) + 'bin\winfsp-msil.dll') then Result := False;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Status: Integer;
begin
  if CurStep = ssPostInstall then begin
    RemoveLegacyHelper(ExpandConstant('{app}\rclone.exe'));
    RemoveLegacyHelper(ExpandConstant('{localappdata}\SviiDysk\tools\1.76.1\rclone.exe'));
  end;
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('winfsp') and NeedsDriver then begin
    if not Exec(ExpandConstant('{sys}\msiexec.exe'), ExpandConstant('/i "{tmp}\winfsp-2.2.26323.msi" /norestart'), '', SW_SHOW, ewWaitUntilTerminated, Status) or
      ((Status <> 0) and (Status <> 3010)) then MsgBox(CustomMessage('DriverError'), mbInformation, MB_OK);
  end;
end;
