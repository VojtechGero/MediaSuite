using System.IO;
using System.Windows;

namespace VideoViewer;

public partial class MainWindow
{
    private string ResolutionText => $"{Player.NaturalVideoWidth} × {Player.NaturalVideoHeight}";

    private void UpdateSummary()
    {
        if (Player.Source == null || !PlayButton.IsEnabled) return;
        var format = Path.GetExtension(Player.Source.LocalPath).TrimStart('.').ToUpperInvariant();
        var index = _videos.Length > 1 ? $"   ·   {_videoIndex + 1} of {_videos.Length}" : "";
        VideoSummary.Text = $"{format}   ·   {ResolutionText}{index}";
        VideoSummary.Visibility = Visibility.Visible;
    }

    private void FooterSizeChanged(object sender, SizeChangedEventArgs e)
    {
        Volume.Width = e.NewSize.Width < 680 ? 64 : 100;
        CopyButton.Visibility = e.NewSize.Width < 660 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void RefreshFrameActions()
    {
        CopyButton.IsEnabled = CanCopyFrame;
        BackFrame.IsEnabled = ForwardFrame.IsEnabled = CanStep;
        PlayButton.ToolTip = _playing ? "Pause (Space)" : "Play (Space)";
    }

    private void SkipBack(object sender, RoutedEventArgs e) => Timeline.Value = Math.Max(0, Timeline.Value - 5);
    private void SkipForward(object sender, RoutedEventArgs e) => Timeline.Value = Math.Min(Timeline.Maximum, Timeline.Value + 5);
}
