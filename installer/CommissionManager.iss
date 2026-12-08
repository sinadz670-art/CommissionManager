#define AppName "Commission Manager"
#define AppVersion "1.2.0"
#define AppExe "CommissionManager.App.exe"

[Setup]
AppId={{B0FBD05A-24CF-4510-AB67-9A800E5761CF}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoDescription=Commission Manager offline desktop application
DefaultDirName={localappdata}\Programs\CommissionManager
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
SetupIconFile=..\src\CommissionManager.App\Assets\CommissionManager.ico
LicenseFile=..\docs\licenses\Windows-SDK.txt
AppMutex=Local\CommissionManager.Desktop
CloseApplications=yes
RestartApplications=no
Compression=lzma2
SolidCompression=yes
OutputDir=..\artifacts\installer
OutputBaseFilename=CommissionManager-Setup-win-x64

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\app\*"; DestDir: "{app}"; Excludes: "*.pdb,security.json"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\security.example.json"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
