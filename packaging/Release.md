## What's new in MediaSuite 1.2.0

- **AudioPlayer** brings back music visualizations. Press **V** during playback, **Tab** to switch between Orbit, Ribbons and Spectrum, and **F11** for fullscreen. Start a shuffled queue with **Shuffle play** or change the speed from 0.5× to 2×.
- **VideoViewer** plays local WebM files through the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Hover over the timeline to preview a scene, jump five seconds in either direction or pause to step through frames and copy a still.
- **ImageViewer** starts a folder slideshow with **F5**. After editing a photo, hold **Space** to compare it with the original. Crop, resize, rotate, flip and pick colors from the bottom toolbar.
- All three apps have updated layouts. The audio and video players remember their volume separately.

## Choose a download

| Windows x64 | Contents |
| --- | --- |
| **MediaSuite-Portable.zip** | All three apps in separate folders |
| ImageViewer.zip | Image browser and editor |
| VideoViewer.zip | Video player with picture-in-picture and frame capture |
| AudioPlayer.zip | Music player with a waveform, visualizations and mini player |

Use Windows 10 version 2004 or later, or Windows 11. Extract the entire ZIP and run the app’s `.exe`. All downloads include .NET. For WebM, install the WebView2 Runtime if it is missing. Other playback formats depend on your Windows codecs.

The apps are unsigned and Windows SmartScreen may show a warning. To check a download, compare the result of `Get-FileHash .\MediaSuite-Portable.zip -Algorithm SHA256` with its entry in `SHA256SUMS.txt`.

[Keyboard shortcuts](https://github.com/VojtechGero/MediaSuite/blob/v1.2.0/docs/SHORTCUTS.md) · [Report an issue](https://github.com/VojtechGero/MediaSuite/issues)
