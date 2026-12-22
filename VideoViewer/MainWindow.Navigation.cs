using MediaSuite.Core;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VideoViewer;

public partial class MainWindow
{
    private string[] _videos = [];
    private int _videoIndex;
    private int _folderVersion;

    private async void IndexFolder(string path)
    {
        int version = ++_folderVersion;
        _videos = [path];
        _videoIndex = 0;
        UpdateArrows(-1);
        try
        {
            var files = await Task.Run(() => Directory.EnumerateFiles(Path.GetDirectoryName(path)!)
                .Where(MediaFormats.Videos.Supports)
                .Order(StringComparer.CurrentCultureIgnoreCase).ToArray());
            if (version != _folderVersion || Player.Source == null)
                return;

            int index = Array.FindIndex(files, file => string.Equals(file, path, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                return;

            _videos = files;
            _videoIndex = index;
            UpdateVideoName(path);
            if (VideoArea.IsMouseOver)
                UpdateArrows(Mouse.GetPosition(VideoArea).X);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // The chosen file may still be playable without directory access.
        }
    }

    private void UpdateVideoName(string path)
    {
        FileName.Text = Path.GetFileName(path);
        UpdateSummary();
        if (_pip)
            Title = FileName.Text;
    }

    private void PreviousVideo(object sender, RoutedEventArgs e) => NavigateVideo(-1);
    private void NextVideo(object sender, RoutedEventArgs e) => NavigateVideo(1);

    private void NavigateVideo(int direction)
    {
        if (Timeline.IsMouseCaptured)
            return;

        for (int step = 1; step < _videos.Length; step++)
        {
            int index = (_videoIndex + step * direction + _videos.Length) % _videos.Length;
            if (!File.Exists(_videos[index]))
                continue;

            _videoIndex = index;
            OpenVideo(_videos[index]);
            return;
        }
    }

    private void VideoMouseMove(object sender, MouseEventArgs e) => UpdateArrows(e.GetPosition(VideoArea).X);
    private void VideoMouseLeave(object sender, MouseEventArgs e) => UpdateArrows(-1);

    private void UpdateArrows(double x)
    {
        const double edge = 64;
        bool inside = _videos.Length > 1 && x >= 0 && x <= VideoArea.ActualWidth;
        PreviousArrow.Visibility = inside && x <= edge ? Visibility.Visible : Visibility.Collapsed;
        NextArrow.Visibility = inside && x >= VideoArea.ActualWidth - edge ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool CanCopyFrame => PlayButton.IsEnabled && !_playing && !Timeline.IsMouseCaptured &&
                                 Player.NaturalVideoWidth > 0 && Player.NaturalVideoHeight > 0;

    private void VideoMenuOpened(object sender, RoutedEventArgs e)
    {
        if (_singleClick.IsEnabled)
            PlayClick(sender, e);

        PlayMenu.Header = _playing ? "Pause" : "Play";
        PlayMenu.Tag = _playing ? "\uE769" : "\uE768";
        PlayMenu.IsEnabled = InfoMenu.IsEnabled = RenameMenu.IsEnabled = PlayButton.IsEnabled;
        PreviousMenu.IsEnabled = NextMenu.IsEnabled = _videos.Length > 1;
        FrameMenu.IsEnabled = CanCopyFrame;
        PreviousFrameMenu.IsEnabled = NextFrameMenu.IsEnabled = CanStep;
        PipMenu.IsEnabled = PlayButton.IsEnabled || _pip;
        PipMenu.Header = _pip ? "Restore window" : "Picture in picture";
        InfoMenu.IsEnabled = PlayButton.IsEnabled && !_pip;
        FullscreenMenu.Header = _fullscreen.Active ? "Exit fullscreen" : "Fullscreen";
        FullscreenMenu.Tag = _fullscreen.Active ? "\uE73F" : "\uE740";
    }

    private BitmapSource CaptureFrame()
    {
        int width = Player.NaturalVideoWidth;
        int height = Player.NaturalVideoHeight;
        // Render just the player, excluding the overlays and the surrounding letterbox.
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var bounds = new Rect(0, 0, width, height);
            if (VisualTreeHelper.GetDrawing(Player.Native)?.Children is [VideoDrawing { Player: { } media }])
                context.DrawVideo(media, bounds);
            else
                context.DrawRectangle(new VisualBrush(Player.Native) { Stretch = Stretch.Fill }, null, bounds);
        }

        var frame = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        frame.Render(visual);
        frame.Freeze();
        return frame;
    }

    private async void CopyFrame(object sender, RoutedEventArgs e)
    {
        if (!CanCopyFrame)
            return;
        try
        {
            var frame = Player.IsWebM ? await Player.CaptureWebMFrame() : CaptureFrame();
            var data = new DataObject();
            data.SetImage(frame);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(frame));
            using var png = new MemoryStream();
            encoder.Save(png);
            png.Position = 0;
            data.SetData("PNG", png);
            Clipboard.SetDataObject(data, true);
            PlaySymbol.Text = "\uE73E";
            PlayOverlay.BeginAnimation(OpacityProperty, (System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames)Resources["TransientFeedback"]);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is TimeoutException or ExternalException or IOException or InvalidOperationException or NotSupportedException)
        {
            MessageBox.Show(this, ex.Message, "Cannot copy frame", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
