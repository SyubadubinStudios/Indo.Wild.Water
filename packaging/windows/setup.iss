; Inno Setup 6. From the repository root:
;   ISCC /DVersion=0.1.0 /DSource=<published folder> /DOutput=<folder> packaging\windows\setup.iss
#ifndef Version
  #define Version "0.1.0"
#endif

[Setup]
AppId={{6E0B4C1F-6E0A-4B52-9C2E-3B2B5C1D7A41}
AppName=Indo Wild Water
AppVersion={#Version}
AppPublisher=Syubadubin Studios
AppPublisherURL=https://github.com/SyubadubinStudios/Indo.Wild.Water
AppCopyright=Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios
DefaultDirName={autopf}\Indo Wild Water
DefaultGroupName=Indo Wild Water
DisableProgramGroupPage=yes
; For the current user unless the player chooses otherwise, so no administrator is needed.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#Output}
OutputBaseFilename=IndoWildWater-{#Version}-windows-x64-setup
SetupIconFile=..\..\src\IndoWildWater.Desktop\icon.ico
UninstallDisplayIcon={app}\IndoWildWater.exe
LicenseFile=..\..\LICENSE
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Indo Wild Water"; Filename: "{app}\IndoWildWater.exe"
Name: "{autodesktop}\Indo Wild Water"; Filename: "{app}\IndoWildWater.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\IndoWildWater.exe"; Description: "{cm:LaunchProgram,Indo Wild Water}"; Flags: nowait postinstall skipifsilent
