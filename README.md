<p align="center">
  <img src="docs/image-viewer.png" width="84" alt="ImageViewer">
  &nbsp;&nbsp;
  <img src="docs/video-viewer.png" width="84" alt="VideoViewer">
  &nbsp;&nbsp;
  <img src="docs/audio-player.png" width="84" alt="AudioPlayer">
</p>

<h1 align="center">MediaSuite</h1>
<p align="center">Three Windows desktop apps for images, video and music, built with C#, WPF and .NET 10.</p>

**ImageViewer** opens photos and screenshots, lets you crop a selection, and copies or saves the result. **VideoViewer** plays local videos and lets you pick a paused frame to copy. **AudioPlayer** plays a folder of music with album art, a seekable waveform and an always-on-top mini player. Each app has its own executable and can be set as a Windows default.

<p align="center">
  <a href="docs/screenshots/image.png"><img src="docs/screenshots/image.png" width="32%" alt="ImageViewer with an adjustable crop selection over a blue spiral"></a>
  <a href="docs/screenshots/video.png"><img src="docs/screenshots/video.png" width="32%" alt="VideoViewer paused on a mountain sunset with the playback controls visible"></a>
  <a href="docs/screenshots/audio.png"><img src="docs/screenshots/audio.png" width="32%" alt="AudioPlayer showing a folder playlist and the waveform of the selected song"></a>
</p>

## Download for Windows x64

[**Get the latest release**](https://github.com/VojtechGero/MediaSuite/releases/latest)

| File | Choose it when… |
| --- | --- |
| [MediaSuite-Portable.zip](https://github.com/VojtechGero/MediaSuite/releases/latest/download/MediaSuite-Portable.zip) | You want all three apps in one download. |
| [ImageViewer.zip](https://github.com/VojtechGero/MediaSuite/releases/latest/download/ImageViewer.zip) | You only need the portable image viewer. |
| [VideoViewer.zip](https://github.com/VojtechGero/MediaSuite/releases/latest/download/VideoViewer.zip) | You only need the portable video player. |
| [AudioPlayer.zip](https://github.com/VojtechGero/MediaSuite/releases/latest/download/AudioPlayer.zip) | You only need the portable audio player. |

The .NET runtime is included. Extract the entire ZIP into a permanent folder and run the app from there. To make it your default, right-click a media file, select **Open with → Choose another app**, browse to the executable and choose **Always**.

The binaries are unsigned and may trigger a Microsoft Defender SmartScreen warning. A matching checksum confirms that the file matches the release. It does not authenticate the publisher. Compare a download's SHA-256 hash with the release's `SHA256SUMS.txt` using PowerShell.

```powershell
Get-FileHash .\MediaSuite-Portable.zip -Algorithm SHA256
```

### From a video to a cropped still

1. Open a video in VideoViewer and press **Space** to pause.
2. Use **,** and **.** to step backward and forward when the frame rate is available.
3. Press **Ctrl+C** to copy the frame at the video's native resolution, without the player controls.
4. In ImageViewer, press **Ctrl+V**, select **Crop**, and drag the edges or corners. Press **Ctrl+C** to copy just the selection, or **Ctrl+S** to save it.

## Run from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run the following in PowerShell.

```powershell
git clone https://github.com/VojtechGero/MediaSuite.git
Set-Location MediaSuite
dotnet restore MediaSuite.slnx
dotnet build MediaSuite.slnx -c Release --no-restore
```

Start any app directly from the build. This leaves your Windows file associations unchanged.

```powershell
.\ImageViewer\bin\Release\net10.0-windows\ImageViewer.exe
.\VideoViewer\bin\Release\net10.0-windows\VideoViewer.exe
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

## Controls

Drop a local file onto any window or press **Ctrl+O**. In ImageViewer and VideoViewer, move the pointer to the left or right edge to reveal folder navigation. In fullscreen, move to the top or bottom edge to reveal the toolbars. Right-click the viewing area for more actions.

| ImageViewer and VideoViewer | Action |
| --- | --- |
| Double-click or F11 | Toggle fullscreen |
| Esc | Cancel a crop, exit the picker or leave picture-in-picture or fullscreen |
| I | Show or hide file information |
| F2 | Rename the file on disk, keeping its extension |

### ImageViewer

| Input | Action |
| --- | --- |
| ← / → | Previous or next image in the folder |
| Mouse wheel | Zoom around the pointer |
| Drag | Pan a zoomed image |
| Ctrl+V | Paste an image or copied file |
| Ctrl+C | Copy the current image or active crop selection |
| Ctrl+S | Save the image or selection as a file |
| Enter / Esc | Apply or cancel a crop |
| L / R | Rotate 90° left or right |
| H / V | Flip horizontally or vertically |
| P | Pick a pixel, click to copy its HEX color, then press Esc to exit |
| Ctrl+Z / Ctrl+Y | Undo or redo an edit |

Open the pencil menu or right-click the image to resize it in pixels. The aspect ratio is locked by default. Edit history stays in memory while you browse the folder. Applying a crop leaves the original file intact. **Save as** suggests a separate file. You can also drop an image from a browser if it provides image data or an accessible image URL.

### VideoViewer

| Input | Action |
| --- | --- |
| Click or Space | Play or pause |
| ← / → | Seek backward or forward five seconds |
| Ctrl+← / Ctrl+→ | Previous or next video in the folder |
| P | Toggle the resizable, always-on-top picture-in-picture window |
| Hover over the timeline | Preview a frame without moving playback |
| Drag the timeline | Scrub silently, then resume if playback was active |
| Mouse wheel over video or volume | Adjust volume |
| M | Mute or restore volume |
| , / . | Step backward or forward while paused |
| Ctrl+C | Copy the paused frame |

Use the speed control in the top toolbar to adjust playback from **50% to 200%**. This only affects playback. Frame stepping uses the reported frame rate, so variable-frame-rate footage can skip or repeat a frame.

### AudioPlayer

Open one song to load its folder in filename order, or select several files to build a playlist. You can also drop a folder onto the window. Click a playlist row to play it. The player reads the title, artist, album and artwork when available.

| Input | Action |
| --- | --- |
| Space | Play or pause |
| Click or drag the waveform | Seek on release |
| ← / → | Seek five seconds |
| Ctrl+← / Ctrl+→ | Previous or next track |
| Mouse wheel outside the playlist / M | Adjust volume / mute |
| S / R | Toggle shuffle / cycle repeat off, all, one |
| P / Esc | Toggle the always-on-top mini player / restore the full window |

AudioPlayer targets Windows 10 version 2004 or later. Windows handles playback. [NAudio](https://github.com/naudio/NAudio) decodes peaks in the background. Tracks longer than two hours or without a compatible waveform decoder keep a simple seek bar.

## Formats

| Operation | Formats |
| --- | --- |
| Open images | JPEG, JFIF, PNG, WebP, GIF, BMP, TIFF, ICO |
| Save images | PNG, JPEG, WebP, BMP, TIFF, GIF |
| Browse videos | MP4, M4V, WMV, AVI, MOV, MKV, WebM, MPG, MPEG |
| Browse audio | MP3, FLAC, WAV, M4A, AAC, WMA, OGG, OPUS (subject to installed Windows codecs) |

ImageViewer displays the first frame of animated GIFs and the first page of multipage TIFF files. It uses SkiaSharp for WebP. VideoViewer uses WPF `MediaElement`, so playback depends on the codecs available in Windows. Files with the same extension can use different codecs.

## Project layout

| Project | Responsibility |
| --- | --- |
| [ImageViewer](ImageViewer/) | Image loading, zoom, cropping, clipboard and export |
| [VideoViewer](VideoViewer/) | Playback, timeline, audio, metadata and frame capture |
| [AudioPlayer](AudioPlayer/) | Music playback, waveform, folder playlist and mini player |
| [MediaSuite.Core](MediaSuite.Core/) | Supported file extensions and file dialog filters |
| [MediaSuite.UI](MediaSuite.UI/) | Shared WPF controls, menus, fullscreen, window theme and rename dialog |

Each app's `Assets` directory contains the vector artwork and a `BuildIcon.ps1` script for regenerating the Windows icon.

## Publishing a release

Use PowerShell 7.2 or newer on Windows with the .NET 10 SDK. Run `./packaging/Build.ps1 -Version 1.1.0` to build locally. The script creates four portable ZIPs and SHA256SUMS.txt, then prints the output directory under `artifacts/`. Run `./packaging/Test.ps1 -Directory <absolute-release-directory>` to test the ZIPs.

The [release workflow](.github/workflows/release.yml) can be run manually to test packaging without publishing. To publish, update [the release notes](packaging/Release.md), commit the changes, and push a new tag in the form `vX.Y.Z`. The workflow tests all portable builds on a fresh Windows runner before creating a GitHub Release.
