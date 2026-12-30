[Setup]
AppName=VN GAMING PC OPTIMIZER
AppVersion=0.2.0
DefaultDirName={autopf}\VN GAMING PC OPTIMIZER
DefaultGroupName=VN GAMING
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=VN_GAMING_PC_OPTIMIZER_SETUP
[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: recursesubdirs
[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"
[Icons]
Name: "{group}\VN GAMING PC OPTIMIZER"; Filename: "{app}\VNOptimizer.exe"
Name: "{autodesktop}\VN GAMING PC OPTIMIZER"; Filename: "{app}\VNOptimizer.exe"; Tasks: desktopicon
