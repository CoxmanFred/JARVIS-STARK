#define MyAppName "JARVIS - Stark Edition"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "JARVIS Project"
#define MyAppExeName "JARVIS.exe"

[Setup]
AppId={{B1A2C3D4-E5F6-4789-ABCD-0123456789AB}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\JARVIS Stark Edition
DefaultGroupName={#MyAppName}
OutputDir=..\dist
OutputBaseFilename=JARVIS-Stark-Setup-x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le bureau"; GroupDescription: "Raccourcis supplémentaires :"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Lancer JARVIS"; Flags: postinstall nowait skipifsilent
