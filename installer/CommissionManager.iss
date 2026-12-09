#define AppName "Commission Manager — International Edition"
#define AppVersion "1.2.0"
#define AppExe "CommissionManager.App.exe"

[Setup]
AppId={{2EA384D6-84FD-457C-9261-12917C1C4CF8}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoDescription=Commission Manager International Edition for Windows
DefaultDirName={localappdata}\Programs\CommissionManager-English
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
SetupIconFile=..\src\CommissionManager.App\Assets\CommissionManager.ico
LicenseFile=..\docs\licenses\Windows-SDK.txt
AppMutex=Local\CommissionManager.English.Desktop
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=no
Compression=lzma2
SolidCompression=yes
OutputDir=..\artifacts\distribution\english
OutputBaseFilename=CommissionManager-English-Setup-win-x64

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\distribution\english\app\*"; DestDir: "{app}"; Excludes: "*.pdb,security.json,*.db,*.db-*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; AppUserModelID: "CommissionManager.English"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon; AppUserModelID: "CommissionManager.English"

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
