#define MyAppName "RecoveryTool"
#define MyAppVersion "1.1.1"
#define MyAppPublisher "wrm1ks"
#define MyAppExeName "RecoveryTool.exe"

[Setup]
AppId={{B1A87B73-3D21-4A8B-9C3F-6F2F1B40A9D2}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\\RecoveryTool
DefaultGroupName={#MyAppName}
UninstallDisplayName={#MyAppName}
OutputDir=..\\dist
OutputBaseFilename=RecoveryTool_Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64
MinVersion=6.1
DisableProgramGroupPage=yes
Uninstallable=yes

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные ярлыки:"; Flags: unchecked

[Files]
Source: "..\\RealmeRecoveryTool\\bin\\Release\\RecoveryTool.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\\RecoveryTool"; Filename: "{app}\\{#MyAppExeName}"
Name: "{autodesktop}\\Realme Recovery Tool"; Filename: "{app}\\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\\{#MyAppExeName}"; Description: "Запустить RecoveryTool"; Flags: postinstall nowait skipifsilent

[Code]
function IsNetFramework45OrLaterInstalled(): Boolean;
var
  ReleaseValue: Cardinal;
begin
  Result := False;

  if IsWin64 then
  begin
    Result :=
      RegQueryDWordValue(HKLM64, 'SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full', 'Release', ReleaseValue) and
      (ReleaseValue >= 378389);

    if not Result then
      Result :=
        RegQueryDWordValue(HKLM32, 'SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full', 'Release', ReleaseValue) and
        (ReleaseValue >= 378389);
  end
  else
  begin
    Result :=
      RegQueryDWordValue(HKLM, 'SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full', 'Release', ReleaseValue) and
      (ReleaseValue >= 378389);
  end;
end;

function InitializeSetup(): Boolean;
var
  ErrorCode: Integer;
begin
  Result := True;

  if not IsNetFramework45OrLaterInstalled() then
  begin
    if MsgBox(
      'Для работы RecoveryTool требуется Microsoft .NET Framework 4.5 или новее.' + #13#10 + #13#10 +
      'Открыть официальный сайт Microsoft для загрузки .NET Framework 4.8?' + #13#10 +
      'После установки Framework запустите RecoveryTool_Setup.exe повторно.',
      mbConfirmation, MB_YESNO) = IDYES then
    begin
      if not ShellExec(
        'open',
        'https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48',
        '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode) then
      begin
        MsgBox(
          'Не удалось открыть сайт Microsoft. Откройте ссылку вручную:' + #13#10 +
          'https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48',
          mbError, MB_OK);
      end;
    end;

    Result := False;
  end;
end;
