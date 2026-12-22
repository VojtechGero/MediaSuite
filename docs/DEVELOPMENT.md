# Building MediaSuite

[MediaSuite](../README.md) contains three independent WPF applications built with C# and .NET 10. Run commands from the repository root unless a step says otherwise.

## Run from source

Use Windows 10 version 2004 or later and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). To play WebM files in VideoViewer, install the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) if it is missing. The SDK comes from NuGet.

```powershell
git clone https://github.com/VojtechGero/MediaSuite.git
Set-Location MediaSuite
dotnet restore MediaSuite.slnx
dotnet build MediaSuite.slnx -c Release --no-restore
```

Start any app directly from the build. This leaves your Windows file associations unchanged.

```powershell
.\ImageViewer\bin\Release\net10.0-windows\ImageViewer.exe
.\VideoViewer\bin\Release\net10.0-windows10.0.19041.0\VideoViewer.exe
.\AudioPlayer\bin\Release\net10.0-windows10.0.19041.0\AudioPlayer.exe
```

You can also pass a file path as the first argument. Quote paths that contain spaces.

```powershell
.\ImageViewer\bin\Release\net10.0-windows\ImageViewer.exe "C:\Photos\Summer trip.jpg"
```

## Developer installation from source

After restoring the solution, close any running copies of the apps and run the following from the repository root.

```powershell
.\Install.ps1
```

The script publishes all three apps to `%LOCALAPPDATA%\Programs\MediaSuite` and registers them under **Open with** and **Default apps** for the current user. To choose which files they open, go to **Settings → Apps → Default apps** and search for each app. The script preserves your current defaults.

To update an installation, pull the latest source, restore the solution and run the script again.

## Project layout

| Project | Responsibility |
| --- | --- |
| [ImageViewer](../ImageViewer/) | Image loading, zoom, cropping, clipboard and export |
| [VideoViewer](../VideoViewer/) | Playback, timeline, WebM surface, metadata and frame capture |
| [AudioPlayer](../AudioPlayer/) | Music playback, waveform, frequency analysis, visualizer and mini player |
| [MediaSuite.Core](../MediaSuite.Core/) | Supported file extensions, file dialog filters and volume preferences |
| [MediaSuite.UI](../MediaSuite.UI/) | Shared WPF controls, menus, fullscreen, window theme and rename dialog |

Each app's `Assets` directory contains the vector artwork and a `BuildIcon.ps1` script for regenerating the Windows icon.

## Playback and local data

- VideoViewer uses WPF MediaElement for most formats. For WebM it creates a WebView2 composition control, serves the embedded player from memory and passes a read-only handle to the selected file. The runtime profile lives under `%LOCALAPPDATA%\MediaSuite\VideoViewer\WebView2`. Thumbnail decoding starts on hover and stops after the pointer leaves the timeline.
- AudioPlayer uses Windows MediaPlayer for playback and [NAudio](https://github.com/naudio/NAudio) for its waveform and visualizer. The visualizer analyzes a short window of samples near the playhead. Switching it off, minimizing the window or entering mini mode releases that reader. Tracks longer than two hours keep a plain seek bar.
- Each player saves its volume under `%LOCALAPPDATA%\MediaSuite`. The queue and image edit history live in memory.

## Publishing a release

Use PowerShell 7.2 or newer on Windows with the .NET 10 SDK. For example, run `./packaging/Build.ps1 -Version 1.2.0` to build locally. The script creates four portable ZIPs and SHA256SUMS.txt, then prints the output directory under `artifacts/`. Run `./packaging/Test.ps1 -Directory <absolute-release-directory>` to test the ZIPs.

The [release workflow](../.github/workflows/release.yml) can be run manually to test packaging without publishing. To publish, update [the release notes](../packaging/Release.md), commit the changes, and push a new tag in the form `vX.Y.Z`. The workflow tests all portable builds on a fresh Windows runner before creating a GitHub Release.
