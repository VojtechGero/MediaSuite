[Setup]
AppId=VojtechGero.MediaSuite
AppName=MediaSuite
AppVersion={#SuiteVersion}
AppPublisher=VojtechGero
AppPublisherURL=https://github.com/VojtechGero/MediaSuite
AppUpdatesURL=https://github.com/VojtechGero/MediaSuite/releases/latest
DefaultDirName={localappdata}\Programs\MediaSuite
DefaultGroupName=MediaSuite
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
ChangesAssociations=yes
DisableProgramGroupPage=yes
DisableDirPage=yes
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
OutputBaseFilename=MediaSuite-Setup
SetupIconFile=..\ImageViewer\Assets\ImageViewer.ico
VersionInfoVersion={#SuiteVersion}.0
CloseApplicationsFilter=ImageViewer.exe,VideoViewer.exe

[Types]
Name: "full"; Description: "Both viewers"
Name: "custom"; Description: "Choose viewers"; Flags: iscustom

[Components]
Name: "ImageViewer"; Description: "ImageViewer"; Types: full
Name: "VideoViewer"; Description: "VideoViewer"; Types: full

[Tasks]
Name: "desktopicon"; Description: "Create desktop shortcuts"; Flags: unchecked

[Files]
Source: "{#PublishDir}\ImageViewer\*"; DestDir: "{app}\ImageViewer"; Components: ImageViewer; Flags: ignoreversion recursesubdirs
Source: "{#PublishDir}\VideoViewer\*"; DestDir: "{app}\VideoViewer"; Components: VideoViewer; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\ImageViewer"; Filename: "{app}\ImageViewer\ImageViewer.exe"; Components: ImageViewer
Name: "{group}\VideoViewer"; Filename: "{app}\VideoViewer\VideoViewer.exe"; Components: VideoViewer
Name: "{userdesktop}\ImageViewer"; Filename: "{app}\ImageViewer\ImageViewer.exe"; Components: ImageViewer; Tasks: desktopicon
Name: "{userdesktop}\VideoViewer"; Filename: "{app}\VideoViewer\VideoViewer.exe"; Components: VideoViewer; Tasks: desktopicon

[Registry]
#include PublishDir + "\..\Associations.iss"

[Code]
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectComponents) and not
     (WizardIsComponentSelected('ImageViewer') or WizardIsComponentSelected('VideoViewer')) then
  begin
    MsgBox('Select at least one viewer.', mbInformation, MB_OK);
    Result := False;
  end;
end;
