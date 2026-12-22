using MediaSuite.UI;
using System.IO;

using System.Windows;
using System.Windows.Threading;

namespace VideoViewer;

public partial class MainWindow
{
    // Give fast double-clicks a short grace period without delaying every click for the full OS interval.
    private readonly DispatcherTimer _singleClick = new(DispatcherPriority.Input)
    {
        Interval = TimeSpan.FromMilliseconds(140)
    };
    private (bool Playing, bool Ended, TimeSpan Position)? _beforeClick;
    private TimeSpan _restorePosition;

    private void ChangeSpeed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        Player.SpeedRatio = e.NewValue / 100;
        Rate.Text = $"{Player.SpeedRatio:0.##}×";
    }

    private void ResetSpeed(object sender, RoutedEventArgs e) => Speed.Value = 100;

    private void RenameVideo(object sender, RoutedEventArgs e)
    {
        if (!PlayButton.IsEnabled || Player.Source == null || Timeline.IsMouseCaptured)
            return;

        string path = Player.Source.LocalPath;
        var dialog = new RenameDialog(path) { Owner = this };
        var position = _playing ? Player.Position : TimeSpan.FromSeconds(Timeline.Value);
        bool play = _playing;
        ResetPlayer();
        dialog.ShowDialog();
        LoadVideo(dialog.NewPath, position, play);
    }

    private void ToggleInfo(object sender, RoutedEventArgs e)
    {
        if (_pip || !PlayButton.IsEnabled)
            return;
        InfoPanel.Visibility = InfoPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        RefreshInfo();
    }

    private record MediaInfo(Dictionary<string, string> Rows, double Fps);
    private Task<MediaInfo>? _mediaInfo;

    private double FrameRate => _mediaInfo is { IsCompletedSuccessfully: true, Result.Fps: > 0 }
        ? _mediaInfo.Result.Fps : Player.EstimatedFps;
    private bool CanStep => CanCopyFrame && Timeline.IsEnabled && FrameRate > 0;

    private void StepFrame(int direction)
    {
        if (!CanStep)
            return;

        double interval = 1 / FrameRate;
        double current = _ended ? Timeline.Maximum : Timeline.Value;
        Timeline.Value = Math.Clamp(current + direction * interval, 0, Timeline.Maximum);
        Elapsed.Text = FormatTime(TimeSpan.FromSeconds(Timeline.Value)) + $".{TimeSpan.FromSeconds(Timeline.Value).Milliseconds:000}";
        PlayOverlay.BeginAnimation(OpacityProperty, null);
    }

    private void PreviousFrame(object sender, RoutedEventArgs e) => StepFrame(-1);
    private void NextFrame(object sender, RoutedEventArgs e) => StepFrame(1);

    private async void RefreshInfo()
    {
        if (InfoPanel.Visibility != Visibility.Visible || Player.Source == null)
            return;

        string path = Player.Source.LocalPath;
        var rows = new Dictionary<string, string>
        {
            ["Source"] = path,
            ["File type"] = Path.GetExtension(path).TrimStart('.').ToUpperInvariant(),
            ["Resolution"] = ResolutionText,
            ["Duration"] = Player.NaturalDuration.HasTimeSpan ? FormatTime(Player.NaturalDuration.TimeSpan) : "Unknown",
            ["Audio"] = Player.HasAudio ? "Yes" : "No"
        };
        try
        {
            var file = new FileInfo(path);
            rows["File size"] = $"{file.Length / 1048576d:N2} MiB";
            rows["Modified"] = file.LastWriteTime.ToString("g");
            rows["Created"] = file.CreationTime.ToString("g");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            rows["File"] = "Unavailable";
        }
        if (Player.EstimatedFps > 0 && _mediaInfo is not { IsCompletedSuccessfully: true, Result.Fps: > 0 })
            rows["Estimated frame rate"] = $"{Player.EstimatedFps:0.#} fps";
        Details.ItemsSource = rows;
        if (_mediaInfo == null)
            return;
        var extra = await _mediaInfo;
        if (ReferenceEquals(Details.ItemsSource, rows) && InfoPanel.Visibility == Visibility.Visible)
            Details.ItemsSource = rows.Concat(extra.Rows).ToArray();
    }

    private static MediaInfo ReadMediaProperties(string path)
    {
        double fps = 0;
        var rows = new Dictionary<string, string>();
        using var properties = VideoProperties.Open(path);
        if (properties != null)
        {
            fps = properties.FrameRate;
            if (fps > 0)
                rows["Frame rate"] = $"{fps:0.###} fps";
            if (properties.Bitrate is > 0 and var bitrate)
                rows["Total bitrate"] = $"{bitrate / 1000d:0.###} kb/s";
            if (properties.SampleRate is > 0 and var sampleRate)
                rows["Audio sample rate"] = $"{sampleRate / 1000d:0.###} kHz";
            if (properties.Channels is > 0 and var channels)
                rows["Audio channels"] = channels.ToString();
        }
        return new MediaInfo(rows, fps);
    }
}
