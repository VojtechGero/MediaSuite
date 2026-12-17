<p align="center">
  <img src="docs/image-viewer.png" width="84" alt="ImageViewer">
  &nbsp;&nbsp;
  <img src="docs/video-viewer.png" width="84" alt="VideoViewer">
</p>

<h1 align="center">MediaSuite</h1>
<p align="center">Two Windows desktop apps for browsing images and playing videos, built with C#, WPF and .NET 10.</p>

**ImageViewer** opens photos and screenshots, lets you crop a selection, and copies or saves the result. **VideoViewer** plays local videos and lets you pick a paused frame to copy. Each has its own executable, so you can use either one as your default Windows app.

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

Start either viewer directly from the build. This leaves your Windows file associations unchanged.

```powershell
.\ImageViewer\bin\Release\net10.0-windows\ImageViewer.exe
.\VideoViewer\bin\Release\net10.0-windows\VideoViewer.exe
```

You can also pass a file path as the first argument. Quote paths that contain spaces.

```powershell
.\ImageViewer\bin\Release\net10.0-windows\ImageViewer.exe "C:\Photos\Summer trip.jpg"
```

## Install for your Windows account

After restoring the solution, close any running copies of both viewers and run the following from the repository root.

```powershell
.\Install.ps1
```

The script publishes both apps to `%LOCALAPPDATA%\Programs\MediaSuite` and registers them under **Open with** and **Default apps** for the current user. To choose which files they open, go to **Settings → Apps → Default apps** and search for each viewer. The installer preserves your current defaults.

To update an installation, pull the latest source, restore the solution and run the script again.

## Controls

Drop a local file onto either window or press **Ctrl+O**. Move the pointer to the left or right edge to reveal folder navigation. In fullscreen, move to the top or bottom edge to reveal the toolbars. Right-click the viewing area for more actions.

| Both apps | Action |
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

## Formats

| Operation | Formats |
| --- | --- |
| Open images | JPEG, JFIF, PNG, WebP, GIF, BMP, TIFF, ICO |
| Save images | PNG, JPEG, WebP, BMP, TIFF, GIF |
| Browse videos | MP4, M4V, WMV, AVI, MOV, MKV, WebM, MPG, MPEG |

ImageViewer displays the first frame of animated GIFs and the first page of multipage TIFF files. It uses SkiaSharp for WebP. VideoViewer uses WPF `MediaElement`, so playback depends on the codecs available in Windows. Files with the same extension can use different codecs.

## Project layout

| Project | Responsibility |
| --- | --- |
| [ImageViewer](ImageViewer/) | Image loading, zoom, cropping, clipboard and export |
| [VideoViewer](VideoViewer/) | Playback, timeline, audio, metadata and frame capture |
| [MediaSuite.Core](MediaSuite.Core/) | Supported file extensions and file dialog filters |
| [MediaSuite.UI](MediaSuite.UI/) | Shared WPF controls, menus, fullscreen, window theme and rename dialog |

Each app's `Assets` directory contains the vector artwork and a `BuildIcon.ps1` script for regenerating the Windows icon.
