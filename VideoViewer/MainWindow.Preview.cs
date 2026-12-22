using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace VideoViewer;

public partial class MainWindow
{
    private readonly DispatcherTimer _previewDelay = new(DispatcherPriority.Background);
    private readonly DispatcherTimer _releasePreview = new() { Interval = TimeSpan.FromSeconds(1) };
    private TimeSpan _hoverTime;
    private bool _previewReady;
    private bool _previewUnavailable;

    private void HoverTimeline(object sender, MouseEventArgs e)
    {
        if (Timeline.IsMouseCaptured || !Timeline.IsEnabled || Player.NaturalVideoWidth == 0 || _pip)
            return;
        ShowPreview(e.GetPosition(Timeline).X);
    }

    private void ShowPreview(double x)
    {
        var track = (Track)Timeline.Template.FindName("PART_Track", Timeline);
        double width = track.Thumb.ActualWidth;
        double fraction = Math.Clamp((x - width / 2) / Math.Max(1, track.ActualWidth - width), 0, 1);
        HoverOffset.X = Math.Clamp(x, width / 2, track.ActualWidth - width / 2) - 1;
        HoverMark.Visibility = Visibility.Visible;
        _hoverTime = TimeSpan.FromSeconds(fraction * Timeline.Maximum);
        PreviewTime.Text = FormatTime(_hoverTime);
        var point = Timeline.TranslatePoint(new Point(x, 0), LayoutRoot);
        Canvas.SetLeft(PreviewCard, Math.Clamp(point.X - 101, 6, Math.Max(6, LayoutRoot.ActualWidth - 208)));
        Canvas.SetTop(PreviewCard, Math.Max(4, point.Y - 150));
        _releasePreview.Stop();
        if (_previewUnavailable)
        {
            PreviewCard.Visibility = Visibility.Visible;
            return;
        }

        // Coalesce pointer events and only open the second decoder on deliberate hover.
        if (!_previewDelay.IsEnabled)
        {
            _previewDelay.Interval = TimeSpan.FromMilliseconds(!_previewReady ? 160 : 70);
            _previewDelay.Start();
        }
    }

    private void PreviewTick(object? sender, EventArgs e)
    {
        _previewDelay.Stop();
        if (Player.Source == null || Timeline.IsMouseCaptured)
            return;
        if (Player.IsWebM)
        {
            Player.RequestPreview(_hoverTime);
            return;
        }
        if (PreviewPlayer.Source == null)
        {
            PreviewPlayer.Source = Player.Source;
            PreviewPlayer.Pause();
        }
        else if (_previewReady)
            DisplayPreview();
    }

    private void ShowWebPreview(System.Windows.Media.Imaging.BitmapSource? frame)
    {
        if (_releasePreview.IsEnabled || !Timeline.IsMouseOver || Timeline.IsMouseCaptured) return;
        _previewReady = frame != null;
        _previewUnavailable = frame == null;
        WebPreview.Source = frame;
        PreviewSurface.Visibility = frame != null ? Visibility.Visible : Visibility.Collapsed;
        PreviewCard.Visibility = Visibility.Visible;
    }

    private void PreviewOpened(object sender, RoutedEventArgs e)
    {
        if (PreviewPlayer.Source == null || PreviewPlayer.Source != Player.Source)
            return;
        _previewReady = true;
        if (!_releasePreview.IsEnabled)
            DisplayPreview();
    }

    private void DisplayPreview()
    {
        PreviewPlayer.Position = _hoverTime;
        PreviewCard.Visibility = Visibility.Visible;
    }

    private void PreviewFailed(object sender, ExceptionRoutedEventArgs e)
    {
        e.Handled = true;
        if (PreviewPlayer.Source == null)
            return;
        _previewUnavailable = true;
        PreviewPlayer.Close();
        PreviewPlayer.Source = null;
        PreviewSurface.Visibility = Visibility.Collapsed;
        if (!_releasePreview.IsEnabled)
            PreviewCard.Visibility = Visibility.Visible;
    }

    private void LeaveTimeline(object sender, MouseEventArgs e) => HidePreview();

    private void HidePreview()
    {
        HoverMark.Visibility = PreviewCard.Visibility = Visibility.Collapsed;
        _previewDelay.Stop();
        if (Player.IsWebM || PreviewPlayer.Source != null)
            _releasePreview.Start();
    }

    private void ClosePreview()
    {
        Player.ReleasePreview();
        WebPreview.Source = null;
        _previewDelay.Stop();
        _releasePreview.Stop();
        HoverMark.Visibility = PreviewCard.Visibility = Visibility.Collapsed;
        _previewReady = _previewUnavailable = false;
        PreviewPlayer.Close();
        PreviewPlayer.Source = null;
        PreviewSurface.Visibility = Visibility.Visible;
    }
}
