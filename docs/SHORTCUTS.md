# MediaSuite controls

[Back to MediaSuite](../README.md)

Drop a local file onto any window or press **Ctrl+O**. In ImageViewer and VideoViewer, move the pointer to the left or right edge to reveal folder navigation. In fullscreen, move to the top or bottom edge to reveal the toolbars. Right-click the viewing area for more actions.

| ImageViewer and VideoViewer | Action |
| --- | --- |
| Double-click or F11 | Toggle fullscreen |
| Esc | Cancel a crop, exit the picker or leave picture-in-picture or fullscreen |
| I | Show or hide file information |
| F2 | Rename the file on disk, keeping its extension |

## ImageViewer

| Input | Action |
| --- | --- |
| ← / → | Previous or next image in the folder |
| F5 | Start or stop a slideshow when the folder has several images |
| Hold Space | Show the original while editing, then release to return to the edit |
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

Choose **Resize** on the bottom toolbar or right-click the image to enter new dimensions. The aspect ratio is locked by default. Edit history stays in memory while you browse the folder. Applying a crop leaves the original file intact. **Save as** suggests a separate file. You can also drop an image from a browser if it provides image data or an accessible image URL.

The slideshow advances every five seconds and wraps around. Press **Esc** to stop it. **F11** toggles fullscreen independently.

## VideoViewer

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

Use the speed control in the top toolbar to adjust playback from **50% to 200%**. This only affects playback. Frame stepping uses the reported frame rate or an estimate from WebM playback. Some videos need a moment of playback before the controls become available. Variable-frame-rate footage can skip or repeat a frame.

## AudioPlayer

Open one song to load its folder in filename order, or select several files to build a playlist. You can also drop a folder onto the window. Click a playlist row to play it. The player reads the title, artist, album and artwork when available. Choose **Shuffle play** to start with a random track, or use **S** to shuffle the upcoming tracks while the current one keeps playing.

| Input | Action |
| --- | --- |
| Space | Play or pause |
| Click or drag the waveform | Seek on release |
| ← / → | Seek five seconds |
| Ctrl+← / Ctrl+→ | Previous or next track |
| Mouse wheel outside the playlist / M | Adjust volume / mute |
| S / R | Toggle shuffle / cycle repeat off, all, one |
| Speed menu | Choose 0.5× to 2× playback |
| V | Show or hide the visualizer |
| Tab | Switch between Orbit, Ribbons and Spectrum while visualizing |
| Double-click the visualization or F11 | Toggle fullscreen visualization |
| Esc | Exit fullscreen, then close the visualizer |
| P / Esc | Toggle the always-on-top mini player / restore the full window |

The visualizer needs a track that the analysis decoder can read. Playback can continue when the waveform or visualizer is unavailable.
