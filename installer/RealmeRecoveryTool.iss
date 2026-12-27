#define MyAppName "Realme Recovery Tool"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "wrm1ks"
#define MyAppExeName "RealmeRecoveryTool.exe"

[Setup]
AppId={{B1A87B73-3D21-4A8B-9C3F-6F2F1B40A9D2}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\Realme Recovery Tool
DefaultGroupName={#MyAppName}
UninstallDisplayName={#MyAppName}
OutputDir=..\dist
OutputBaseFilename=RealmeRecoveryTool_Setup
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
Source: "..\RealmeRecoveryTool\bin\Release\RealmeRecoveryTool.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Realme Recovery Tool"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\Realme Recovery Tool"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Запустить Realme Recovery Tool"; Flags: postinstall nowait skipifsilent
