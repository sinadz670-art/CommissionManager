#ifndef Edition
  #error Edition must be Persian or International
#endif
#ifndef StageDirectory
  #error A staged self-contained build is required
#endif
#ifndef DistributionDirectory
  #error A distribution directory is required
#endif
#define AppVersion "1.2.0"
#define AppExe "CommissionManager.App.exe"

#if Edition == "International"
  #define AppName "Commission Manager — International Edition"
  #define InstallerGuid "{2EA384D6-84FD-457C-9261-12917C1C4CF8}"
  #define InstallDirectory "CommissionManager-English"
  #define RuntimeMutex "Local\CommissionManager.English.Desktop"
  #define PackageName "CommissionManager-English-Setup-win-x64"
  #define Description "Commission Manager International Edition for Windows"
#elif Edition == "Persian"
  #define AppName "Commission Manager"
  #define InstallerGuid "{B0FBD05A-24CF-4510-AB67-9A800E5761CF}"
  #define InstallDirectory "CommissionManager"
  #define RuntimeMutex "Local\CommissionManager.Desktop"
  #define PackageName "CommissionManager-Persian-Setup-win-x64"
  #define Description "Commission Manager offline desktop application"
#else
  #error Unsupported edition
#endif

[Setup]
AppId={{#InstallerGuid}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#Description}
DefaultDirName={localappdata}\Programs\{#InstallDirectory}
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
SetupIconFile=..\src\CommissionManager.App\Assets\CommissionManager.ico
LicenseFile=..\docs\licenses\Windows-SDK.txt
AppMutex={#RuntimeMutex}
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=no
Compression=lzma2
SolidCompression=yes
OutputDir={#DistributionDirectory}
OutputBaseFilename={#PackageName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#StageDirectory}\*"; DestDir: "{app}"; Excludes: "*.pdb,security.json,*.db,*.db-*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
#if Edition == "International"
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; AppUserModelID: "CommissionManager.English"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon; AppUserModelID: "CommissionManager.English"
#else
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
#endif

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
