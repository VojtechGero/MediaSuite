<h1 align="center">MediaSuite</h1>
<p align="center">Three portable apps for viewing photos, watching videos and playing music on Windows.</p>

<p align="center">
  <a href="https://github.com/VojtechGero/MediaSuite/releases/latest/download/MediaSuite-Portable.zip"><strong>Download for Windows x64</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/VojtechGero/MediaSuite/releases/latest">Release notes</a>
  &nbsp; · &nbsp; <a href="docs/SHORTCUTS.md">Keyboard shortcuts</a>
</p>

![MediaSuite on Windows with a photo crop, a paused video and a folder of music](docs/screenshots/suite.png)

**Just need one app?** Download [ImageViewer](https://github.com/VojtechGero/MediaSuite/releases/latest/download/ImageViewer.zip), [VideoViewer](https://github.com/VojtechGero/MediaSuite/releases/latest/download/VideoViewer.zip) or [AudioPlayer](https://github.com/VojtechGero/MediaSuite/releases/latest/download/AudioPlayer.zip) separately. Each works on its own and can be your default for its file types.

> **Development preview**
>
> The screenshots show the current source. The redesigned controls, slideshow, dedicated WebM player and audio visualizer are newer than [v1.1.0](https://github.com/VojtechGero/MediaSuite/releases/tag/v1.1.0). Check the release notes for the features in your download.

## Get started

Extract the entire ZIP into a folder you want to keep. Open the app’s `.exe` and drop in a file, or press **Ctrl+O**. All downloads include .NET and run without an installer.

To open files directly from File Explorer, right-click a file, select **Open with → Choose another app**, browse to the executable and choose **Always**.

## <img src="docs/image-viewer.png" width="28" alt=""> ImageViewer

Browse a folder with the arrow keys or press **F5** for a slideshow. Paste a screenshot with **Ctrl+V**, drag the crop handles and press **Ctrl+C** to copy just the selection. You can also resize, rotate, flip and pick colors.

Hold **Space** to compare your edit with the original. Undo and redo stay available when you move between photos in the same session. **Save as** lets you write the result to a separate file.

[View the editing tools](docs/screenshots/image.png) · [See the crop controls](docs/screenshots/crop.png)

## <img src="docs/video-viewer.png" width="28" alt=""> VideoViewer

Hover over the timeline to preview a scene. Drag to scrub silently or press **P** to keep a small player above other windows. Change the playback speed from 0.5× to 2× in the top bar.

**To turn a video frame into a cropped still**, pause with **Space**. Use **,** and **.** to step through frames when the frame rate is available. Press **Ctrl+C** to copy the frame at its original resolution, then paste it into ImageViewer with **Ctrl+V**.

[See the playback controls](docs/screenshots/video.png)

## <img src="docs/audio-player.png" width="28" alt=""> AudioPlayer

Open a song to queue the rest of its folder, or drop in a selection of tracks. Start **Shuffle play**, seek on the waveform or press **P** for an always-on-top mini player. The queue lasts until you close the app.

Press **V** to see the music. **Orbit**, **Ribbons** and **Spectrum** react to the frequencies in the current track. Press **Tab** to change the effect and **F11** to fill the screen.

<p align="center">
  <a href="docs/screenshots/visualizer.gif"><img src="docs/screenshots/visualizer.gif" alt="The Orbit visualizer moving with a playing track in AudioPlayer" width="720"></a>
</p>

[See the playlist](docs/screenshots/audio.png) · [Mini player](docs/screenshots/mini.png) · [Ribbons](docs/screenshots/ribbons.png) · [Spectrum](docs/screenshots/spectrum.png)

## Formats and compatibility

Use Windows 10 version 2004 or later, or Windows 11, on x64.

| App | Files |
| --- | --- |
| ImageViewer | JPEG, JFIF, PNG, WebP, GIF, BMP, TIFF, ICO |
| VideoViewer | MP4, M4V, MOV, MKV, WebM, AVI, WMV, MPG, MPEG |
| AudioPlayer | MP3, FLAC, WAV, M4A, AAC, WMA, OGG, Opus |

ImageViewer saves PNG, JPEG, WebP, GIF, BMP and TIFF. It displays the first frame of an animated GIF and the first page of a multipage TIFF.

The development build uses the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) for local WebM playback. Other video and audio formats depend on the codecs installed in Windows. Files with the same extension can use different codecs.

<details>
<summary>Verifying a download</summary>

The apps are unsigned, so Windows SmartScreen may show a warning. To check a download, compare the SHA-256 hash from PowerShell with the matching line in [SHA256SUMS.txt](https://github.com/VojtechGero/MediaSuite/releases/latest/download/SHA256SUMS.txt).

```powershell
Get-FileHash .\MediaSuite-Portable.zip -Algorithm SHA256
```

A matching hash confirms that the archive matches the published file. It cannot verify the publisher’s identity.

</details>

---

[All controls](docs/SHORTCUTS.md) · [Build from source](docs/DEVELOPMENT.md) · [Report an issue](https://github.com/VojtechGero/MediaSuite/issues)
