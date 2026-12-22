## What's new in MediaSuite 1.2.1

This patch focuses on AudioPlayer. If you already have 1.2.0, you can update just the audio player.

- The waveform and album artwork now reuse rendered layers. The visualizer skips drawing the playlist behind it.
- The speed selector opens inside the player window and highlights the current speed.
- Spectrum now responds across all 48 bands, including the low frequencies that previously stayed blank on common sample rates.
- Skipping through tracks avoids unnecessary waveform decoding. Album art decoding runs in the background.

All portable packages now include license files from the bundled .NET runtime packs and the runtime's third-party notices.

## Choose a download

| Windows x64 | Contents |
| --- | --- |
| **MediaSuite-Portable.zip** | All three apps in separate folders |
| ImageViewer.zip | Image browser and editor |
| VideoViewer.zip | Video player with picture-in-picture and frame capture |
| AudioPlayer.zip | Music player with a waveform, visualizations and mini player |

Use Windows 10 version 2004 or later, or Windows 11. Extract the entire ZIP and run the app’s `.exe`. All downloads include .NET. For WebM, install the WebView2 Runtime if it is missing. Other playback formats depend on your Windows codecs.

The apps are unsigned and Windows SmartScreen may show a warning. To check a download, compare the result of `Get-FileHash .\MediaSuite-Portable.zip -Algorithm SHA256` with its entry in `SHA256SUMS.txt`.

[Keyboard shortcuts](https://github.com/VojtechGero/MediaSuite/blob/v1.2.1/docs/SHORTCUTS.md) · [Report an issue](https://github.com/VojtechGero/MediaSuite/issues)
