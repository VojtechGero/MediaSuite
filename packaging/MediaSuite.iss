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
CloseApplicationsFilter=ImageViewer.exe,VideoViewer.exe,AudioPlayer.exe

[Types]
Name: "full"; Description: "All apps"
Name: "custom"; Description: "Choose apps"; Flags: iscustom

[Components]
Name: "ImageViewer"; Description: "ImageViewer"; Types: full
Name: "VideoViewer"; Description: "VideoViewer"; Types: full
Name: "AudioPlayer"; Description: "AudioPlayer"; Types: full

[Tasks]
Name: "desktopicon"; Description: "Create desktop shortcuts"; Flags: unchecked

[Files]
Source: "{#PublishDir}\ImageViewer\*"; DestDir: "{app}\ImageViewer"; Components: ImageViewer; Flags: ignoreversion recursesubdirs
Source: "{#PublishDir}\VideoViewer\*"; DestDir: "{app}\VideoViewer"; Components: VideoViewer; Flags: ignoreversion recursesubdirs
Source: "{#PublishDir}\AudioPlayer\*"; DestDir: "{app}\AudioPlayer"; Components: AudioPlayer; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\ImageViewer"; Filename: "{app}\ImageViewer\ImageViewer.exe"; Components: ImageViewer
Name: "{group}\VideoViewer"; Filename: "{app}\VideoViewer\VideoViewer.exe"; Components: VideoViewer
Name: "{group}\AudioPlayer"; Filename: "{app}\AudioPlayer\AudioPlayer.exe"; Components: AudioPlayer
Name: "{userdesktop}\ImageViewer"; Filename: "{app}\ImageViewer\ImageViewer.exe"; Components: ImageViewer; Tasks: desktopicon
Name: "{userdesktop}\VideoViewer"; Filename: "{app}\VideoViewer\VideoViewer.exe"; Components: VideoViewer; Tasks: desktopicon
Name: "{userdesktop}\AudioPlayer"; Filename: "{app}\AudioPlayer\AudioPlayer.exe"; Components: AudioPlayer; Tasks: desktopicon

[Registry]
#include PublishDir + "\..\Associations.iss"

[Code]
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectComponents) and not
     (WizardIsComponentSelected('ImageViewer') or WizardIsComponentSelected('VideoViewer') or WizardIsComponentSelected('AudioPlayer')) then
  begin
    MsgBox('Select at least one app.', mbInformation, MB_OK);
    Result := False;
  end;
end;
