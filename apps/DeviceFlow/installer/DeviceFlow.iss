; Inno Setup script: builds DeviceFlow-Setup-<version>.exe from the published DeviceFlow.exe.
; Build with:  iscc /DMyAppVersion=0.1.0 installer\DeviceFlow.iss   (run from apps\DeviceFlow)

#ifndef MyAppVersion
  #define MyAppVersion "0.1.0"
#endif

[Setup]
AppId={{44C60E5C-77E1-4EFF-A90E-29941946443F}
AppName=DeviceFlow
AppVersion={#MyAppVersion}
AppPublisher=DeviceFlow
DefaultDirName={autopf}\DeviceFlow
DefaultGroupName=DeviceFlow
DisableProgramGroupPage=yes
OutputDir=..\publish
OutputBaseFilename=DeviceFlow-Setup-{#MyAppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequired=admin
UninstallDisplayIcon={app}\DeviceFlow.exe
UninstallDisplayName=DeviceFlow
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\Assets\DeviceFlow.ico

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "..\publish\DeviceFlow.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\DeviceFlow"; Filename: "{app}\DeviceFlow.exe"
Name: "{group}\Uninstall DeviceFlow"; Filename: "{uninstallexe}"
Name: "{autodesktop}\DeviceFlow"; Filename: "{app}\DeviceFlow.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\DeviceFlow.exe"; Description: "Open DeviceFlow"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Remove "Start with Windows" if it was turned on, so nothing is left behind.
Filename: "{sys}\reg.exe"; Parameters: "delete HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v DeviceFlow /f"; Flags: runhidden; RunOnceId: "RemoveStartup"
