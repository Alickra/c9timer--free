; C9Timer Inno Setup Script
; 用法: ISCC.exe /DPublishDir=..\publish\win-x64 /DAppArch=x64 C9Timer.iss

#ifndef PublishDir
  #define PublishDir "..\publish\win-x64"
#endif

#ifndef AppArch
  #define AppArch "x64"
#endif

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define AppName "C9 Timer"
#define AppPublisher "Alickra"
#define AppExeName "C9Timer.exe"
#define AppUrl "https://github.com/Alickra/C9Timer"

[Setup]
AppId={{30F25CA1-CDB5-4E78-961A-172DCE2324B1}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
DefaultDirName={autopf}\C9Timer
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=..\output\{#AppArch}
OutputBaseFilename=C9Timer-{#AppVersion}-{#AppArch}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
UninstallDisplayName={#AppName}
CloseApplications=force
RestartApplications=no

; 根据架构设置兼容性
#if AppArch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#elif AppArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[Tasks]
Name: "desktopicon"; Description: "Create desktop shortcut"; GroupDescription: "Additional options:"; Flags: checkedonce
Name: "autostart"; Description: "Start with Windows"; GroupDescription: "Additional options:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\卸载 {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
; 开机自启
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "C9Timer"; ValueData: """{app}\{#AppExeName}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#AppExeName}"; Description: "启动 {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\C9Timer"
