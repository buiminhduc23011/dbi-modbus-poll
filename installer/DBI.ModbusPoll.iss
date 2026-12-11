; DBI Modbus Poll installer (Inno Setup 6/7).
; Version and publish root are supplied by build/build-installer.ps1 so the
; setup file name, Programs & Features entry and About footer all match.

#define AppName "DBI Modbus Poll"
#define AppExe "DBI.ModbusPoll.App.exe"

#ifndef AppVersion
  #define AppVersion "0.0.0-local"
#endif

#ifndef AppVersionNumeric
  #define AppVersionNumeric "0.0.0"
#endif

#ifndef PublishRoot
  #define PublishRoot "..\artifacts\publish\win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif

[Setup]
AppId={{6F6B6E0A-7C1E-4E9E-9B9F-0D1F7B0B5A21}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=DBI
AppPublisherURL=https://dbivn.com/
AppSupportURL=https://dbivn.com/
AppUpdatesURL=https://dbivn.com/
VersionInfoCompany=DBI
VersionInfoDescription={#AppName} Setup {#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersionNumeric}
VersionInfoVersion={#AppVersionNumeric}
DefaultDirName={autopf}\DBI Modbus Poll
DefaultGroupName=DBI Modbus Poll
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
OutputDir={#OutputDir}
OutputBaseFilename=DBI-ModbusPoll-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\DBI.ModbusPoll.App\App.ico
UninstallDisplayIcon={app}\main\{#AppExe}
CloseApplications=force
RestartApplications=no
MinVersion=10.0

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishRoot}\main\*"; DestDir: "{app}\main"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\DBI Modbus Poll"; Filename: "{app}\main\{#AppExe}"
Name: "{group}\DBI Website"; Filename: "https://dbivn.com/"
Name: "{autodesktop}\DBI Modbus Poll"; Filename: "{app}\main\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKLM64; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{#AppExe}"; ValueType: string; ValueName: ""; ValueData: "{app}\main\{#AppExe}"; Flags: uninsdeletekey

[Run]
Filename: "{app}\main\{#AppExe}"; Description: "Launch DBI Modbus Poll"; Flags: nowait postinstall skipifsilent
