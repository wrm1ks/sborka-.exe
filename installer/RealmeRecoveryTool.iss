#define MyAppName "RecoveryTool"
#define MyAppVersion "1.1.2"
#define MyAppPublisher "wrm1ks"
#define MyAppExeName "RecoveryTool.exe"

[Setup]
AppId={{B1A87B73-3D21-4A8B-9C3F-6F2F1B40A9D2}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\RecoveryTool
DefaultGroupName={#MyAppName}
UninstallDisplayName={#MyAppName}
OutputDir=..\dist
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
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные ярлыки:"; Flags: unchecked

[Files]
Source: "..\RealmeRecoveryTool\bin\Release\RecoveryTool.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\RecoveryTool"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\RecoveryTool"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Запустить RecoveryTool"; Flags: postinstall nowait skipifsilent

[Code]
function IsNetFramework45OrLaterInstalled(): Boolean;
var
  ReleaseValue: Cardinal;
begin
  Result := False;
  if IsWin64 then
  begin
    Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseValue) and (ReleaseValue >= 378389);
    if not Result then
      Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseValue) and (ReleaseValue >= 378389);
  end
  else
    Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseValue) and (ReleaseValue >= 378389);
end;

function InitializeSetup(): Boolean;
var
  InstallerPath: String;
  ResultCode: Integer;
  Downloaded: Boolean;
begin
  Result := True;

  if IsNetFramework45OrLaterInstalled() then
    exit;

  if MsgBox(
    'Для работы RecoveryTool требуется Microsoft .NET Framework 4.5 или новее.' + #13#10 + #13#10 +
    'Скачать официальный автономный установщик Microsoft .NET Framework 4.8 и запустить его автоматически?',
    mbConfirmation, MB_YESNO) <> IDYES then
  begin
    Result := False;
    exit;
  end;

  try
    InstallerPath := ExpandConstant('{tmp}\NDP48-x86-x64-AllOS-ENU.exe');
    WizardForm := nil;
    Downloaded := DownloadTemporaryFile(
      'https://go.microsoft.com/fwlink/?linkid=2088631',
      'NDP48-x86-x64-AllOS-ENU.exe', '', nil, '', '');
    if not Downloaded then
    begin
      MsgBox('Не удалось скачать .NET Framework с серверов Microsoft. Проверьте подключение к интернету и попробуйте снова.', mbError, MB_OK);
      Result := False;
      exit;
    end;
    InstallerPath := ExpandConstant('{tmp}\NDP48-x86-x64-AllOS-ENU.exe');

    if not Exec(InstallerPath, '/q /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
    begin
      MsgBox('Не удалось запустить установщик .NET Framework.', mbError, MB_OK);
      Result := False;
      exit;
    end;

    if (ResultCode <> 0) and (ResultCode <> 3010) then
    begin
      MsgBox('Установка .NET Framework завершилась с кодом ' + IntToStr(ResultCode) + '. Возможно, Windows 7 требует Service Pack 1 и обновления.', mbError, MB_OK);
      Result := False;
      exit;
    end;

    if not IsNetFramework45OrLaterInstalled() then
    begin
      MsgBox('Установщик .NET Framework завершился, но система пока не подтверждает его наличие. Перезагрузите компьютер и запустите RecoveryTool_Setup.exe повторно.', mbInformation, MB_OK);
      Result := False;
      exit;
    end;
  except
    MsgBox('Не удалось загрузить или установить .NET Framework. Установщик RecoveryTool будет закрыт.', mbError, MB_OK);
    Result := False;
  end;
end;
