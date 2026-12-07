; Inno Setup 6 script for DuelPCRustMapHide (gaming-PC app).
; 1) Build the app in Visual Studio as Release.
; 2) Install Inno Setup 6 (jrsoftware.org), open this file, press Compile (Ctrl+F9).
; Output: installer\Output\DuelPCRustMapHide-Setup.exe
; No admin rights needed; .NET Framework 4.7.2 ships with Windows 10 1803+ and Windows 11.

#define AppName "DuelPCRustMapHide"
#define AppVersion "1.0.0"
#define AppPublisher "RaccoonFacts"
#define AppExe "DuelPCRustMapHide.exe"
#define BuildDir "..\DuelPCRustMapHide\bin\Release"

[Setup]
AppId={{A4716085-3163-464B-A814-279EB5F195F7}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=Output
OutputBaseFilename={#AppName}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExe}

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "{#BuildDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\{#AppExe}.config"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\Arduino\*"; DestDir: "{app}\Arduino"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Arduino sketches"; Filename: "{app}\Arduino"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent
