[Setup]
AppId={{8F3B7C2A-1D4E-4B91-9A2F-7E12C4B5A901}
AppName=锐调 RuiTune
AppVersion=0.1.0
AppPublisher=孙小强
DefaultDirName={autopf}\RuiTune
DefaultGroupName=锐调 RuiTune
OutputDir=..\dist
OutputBaseFilename=RuiTune-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut (创建桌面快捷方式)"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "..\publish\RuiTune.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\锐调 RuiTune"; Filename: "{app}\RuiTune.exe"
Name: "{commondesktop}\锐调 RuiTune"; Filename: "{app}\RuiTune.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\RuiTune.exe"; Description: "启动 锐调 RuiTune"; Flags: nowait postinstall skipifsilent
