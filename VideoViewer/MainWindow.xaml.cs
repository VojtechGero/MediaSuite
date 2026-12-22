using MediaSuite.Core;
using MediaSuite.UI;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media.Animation;

namespace VideoViewer;

public partial class MainWindow : Window
{
    private readonly Fullscreen _fullscreen = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private bool _playing;
    private bool _ended;
    private bool _syncing;
    private readonly DispatcherTimer _previewTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(50)
    };
    private TimeSpan? _pendingPreview;
    private bool? _muteBeforeSeek;
    private bool _resumeAfterSeek;
    private double _previousVolume = 0.6;

    public MainWindow()
    {
        InitializeComponent();
        WindowTheme.Apply(this);
        _previewDelay.Tick += PreviewTick;
        _releasePreview.Tick += (_, _) => ClosePreview();
        _pipHide.Tick += (_, _) => HidePipControls();
        _singleClick.Tick += (_, _) => PlayClick(this, new RoutedEventArgs());
        Player.Opened += Opened;
        Player.Ended += Ended;
        Player.Failed += Failed;
        Player.MetadataChanged += RefreshMedia;
        Player.PreviewReady += ShowWebPreview;
        Volume.Value = PlaybackVolume.Load("VideoViewer", Volume.Value);
        Player.Volume = Volume.Value;
        _timer.Tick += (_, _) => UpdatePosition(Player.Position);
        _previewTimer.Tick += (_, _) => ApplyPendingPreview();
        Closed += (_, _) => { PlaybackVolume.Save("VideoViewer", Volume.Value); ResetPlayer(); };
        Loaded += (_, _) =>
        {
            if (Environment.GetCommandLineArgs() is [_, string path, ..] && File.Exists(path) && MediaFormats.Videos.Supports(path))
                OpenVideo(Path.GetFullPath(path));
        };
    }

    private void Browse(object sender, ExecutedRoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Open video", Filter = MediaFormats.Videos.Filter };
        if (dialog.ShowDialog(this) == true)
            OpenVideo(dialog.FileName);
    }

    private void ResetPlayer()
    {
        ClosePreview();
        _singleClick.Stop();
        _beforeClick = null;
        PlayOverlay.BeginAnimation(OpacityProperty, null);
        _resumeAfterSeek = false;
        _pendingPreview = null;
        _previewTimer.Stop();
        Timeline.ReleaseMouseCapture();
        _timer.Stop();
        Player.Close();
        _playing = _ended = false;
        Timeline.IsEnabled = PlayButton.IsEnabled = false;
        PlayButton.Content = "\uE768";
        UpdatePosition(TimeSpan.Zero);
        VideoSummary.Visibility = Visibility.Collapsed;
        ErrorDetail.Visibility = Visibility.Collapsed;
        Duration.Text = "00:00";
    }

    private void OpenVideo(string path) => LoadVideo(path, TimeSpan.Zero, true);

    private void LoadVideo(string path, TimeSpan position, bool play)
    {
        ResetPlayer();
        _mediaInfo = Task.Run(() => ReadMediaProperties(path));
        _restorePosition = position;
        if (_videos.Length == 0 || !string.Equals(_videos[_videoIndex], path, StringComparison.OrdinalIgnoreCase))
            IndexFolder(path);
        UpdateVideoName(path);
        Empty.Visibility = Visibility.Collapsed;
        Loading.Visibility = Visibility.Visible;
        if (!_pip && !_fullscreen.Active) Footer.Visibility = Visibility.Visible;
        Player.Open(path);
        SetPlaying(play);
    }

    private async void Opened()
    {
        var info = _mediaInfo;
        PlayButton.IsEnabled = true;
        Loading.Visibility = Visibility.Collapsed;
        RefreshMedia();
        if (_restorePosition > TimeSpan.Zero)
        {
            // Finish MediaOpened before seeking. Some native decoders discard seeks made inside it.
            var target = _restorePosition;
            _restorePosition = TimeSpan.Zero;
            await Dispatcher.Yield();
            if (info != _mediaInfo || !PlayButton.IsEnabled) return;
            Player.Position = target;
            UpdatePosition(target);
        }
        if (info != null && !info.IsCompleted)
        {
            await info;
            if (info == _mediaInfo && PlayButton.IsEnabled)
                RefreshFrameActions();
        }
    }

    private void RefreshMedia()
    {
        if (Player.NaturalDuration.HasTimeSpan)
        {
            var length = Player.NaturalDuration.TimeSpan;
            Timeline.Maximum = length.TotalSeconds;
            Timeline.IsEnabled = length > TimeSpan.Zero;
            Duration.Text = FormatTime(length);
        }
        UpdateSummary();
        RefreshFrameActions();
        RefreshInfo();
    }

    private void Failed(string message)
    {
        ResetPlayer();
        if (_pip)
            ExitPip();
        InfoPanel.Visibility = Visibility.Collapsed;
        Loading.Visibility = Footer.Visibility = Visibility.Collapsed;
        Prompt.Text = "Couldn’t open this video";
        ErrorDetail.Text = message;
        ErrorDetail.Visibility = Visibility.Visible;
        Empty.Visibility = Visibility.Visible;
        RefreshFrameActions();
    }

    private void Ended()
    {
        if (Timeline.IsMouseCaptured)
            return;
        SetPlaying(false);
        _ended = true;
        if (Timeline.IsEnabled)
            UpdatePosition(TimeSpan.FromSeconds(Timeline.Maximum));
    }

    private void SetPlaying(bool play)
    {
        if (play)
        {
            if (_ended)
                Player.Position = TimeSpan.Zero;
            _ended = false;
            Player.Play();
        }
        else
            Player.Pause();

        if (!play && _playing && PlayButton.IsEnabled && !Timeline.IsMouseCaptured)
            UpdatePosition(Player.Position);
        _playing = play;
        RefreshFrameActions();
        _timer.IsEnabled = play;
        PlayButton.Content = play ? "\uE769" : "\uE768";
    }

    private static string FormatTime(TimeSpan time) => time.TotalHours >= 1
        ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
        : $"{time.Minutes:00}:{time.Seconds:00}";

    private void UpdatePosition(TimeSpan position)
    {
        if (Timeline.IsMouseCaptureWithin)
            return;
        _syncing = true;
        Timeline.Value = position.TotalSeconds;
        _syncing = false;
        Elapsed.Text = FormatTime(position);
    }

    private void StartSliderDrag(object sender, MouseButtonEventArgs e)
    {
        var slider = (Slider)sender;
        if (!slider.CaptureMouse())
            return;

        e.Handled = true;
        if (slider == Timeline)
        {
            HidePreview();
            _muteBeforeSeek = Player.IsMuted;
            Player.IsMuted = true;
            _resumeAfterSeek = _playing;
            if (_playing)
                SetPlaying(false);
        }
        SetSliderPosition(slider, e.GetPosition(slider).X);
    }

    private void MoveSliderDrag(object sender, MouseEventArgs e)
    {
        var slider = (Slider)sender;
        if (!slider.IsMouseCaptured)
            return;

        if (e.LeftButton == MouseButtonState.Pressed)
            SetSliderPosition(slider, e.GetPosition(slider).X);
        e.Handled = true;
    }

    private void StopSliderDrag(object sender, MouseButtonEventArgs e)
    {
        var slider = (Slider)sender;
        if (!slider.IsMouseCaptured)
            return;

        SetSliderPosition(slider, e.GetPosition(slider).X);
        slider.ReleaseMouseCapture();
        e.Handled = true;
    }

    private static void SetSliderPosition(Slider slider, double x)
    {
        // The thumb centre travels between half a thumb width and the opposite inset.
        var track = (Track)slider.Template.FindName("PART_Track", slider);
        double width = track.Thumb.ActualWidth;
        double travel = track.ActualWidth - width;
        if (travel <= 0)
            return;

        double fraction = Math.Clamp((x - width / 2) / travel, 0, 1);
        double value = slider.Minimum + fraction * (slider.Maximum - slider.Minimum);
        slider.Value = slider.IsSnapToTickEnabled ? Math.Round(value / slider.TickFrequency) * slider.TickFrequency : value;
    }

    private void ApplyPendingPreview()
    {
        _previewTimer.Stop();
        if (_pendingPreview is not TimeSpan position)
            return;

        _pendingPreview = null;
        Player.Position = position;
    }

    private void FinishSeek(object sender, MouseEventArgs e)
    {
        if (_muteBeforeSeek is not bool muted)
            return;

        // Commit the last pointer position even when released between preview frames.
        ApplyPendingPreview();
        if (Timeline.IsEnabled && Timeline.Value >= Timeline.Maximum)
            _ended = true;
        else if (_resumeAfterSeek)
            SetPlaying(true);
        Player.IsMuted = muted;
        _muteBeforeSeek = null;
        _resumeAfterSeek = false;
        RefreshFrameActions();
    }

    private void Seek(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing || !Timeline.IsEnabled)
            return;

        _ended = false;
        var position = TimeSpan.FromSeconds(e.NewValue);
        if (!_playing || (int)e.OldValue != (int)e.NewValue)
            Elapsed.Text = FormatTime(position);

        if (_muteBeforeSeek.HasValue)
        {
            // Keep the thumb live and send only the latest target to the decoder.
            _pendingPreview = position;
            if (!_previewTimer.IsEnabled)
                _previewTimer.Start();
        }
        else
            Player.Position = position;
    }
    private void VolumeWheel(object sender, MouseWheelEventArgs e)
    {
        double change = 0.05 * e.Delta / Mouse.MouseWheelDeltaForOneLine;
        Volume.Value = Math.Clamp(Math.Round(Volume.Value + change, 6), Volume.Minimum, Volume.Maximum);
        VolumeOverlay.BeginAnimation(OpacityProperty, (DoubleAnimationUsingKeyFrames)Resources["TransientFeedback"]);
        e.Handled = true;
    }

    private void VolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        Player.Volume = e.NewValue;
        if (VolumePercent != null)
            VolumePercent.Text = $"{e.NewValue * 100:0}%";
        if (Speaker != null)
            Speaker.Content = e.NewValue == 0 ? "\uE74F" : "\uE767";
    }

    private void MuteClick(object sender, RoutedEventArgs e)
    {
        if (Volume.Value > 0)
        {
            _previousVolume = Volume.Value;
            Volume.Value = 0;
        }
        else
            Volume.Value = _previousVolume;
    }

    private void PlayClick(object sender, RoutedEventArgs e)
    {
        _singleClick.Stop();
        if (!PlayButton.IsEnabled || Timeline.IsMouseCaptured)
            return;
        SetPlaying(!_playing);
        PlaySymbol.Text = _playing ? "\uE768" : "\uE769";
        PlayOverlay.BeginAnimation(OpacityProperty, (DoubleAnimationUsingKeyFrames)Resources["TransientFeedback"]);
    }

    private void VideoClick(object sender, MouseButtonEventArgs e)
    {
        if (!PlayButton.IsEnabled)
            return;
        if (e.ClickCount == 1)
        {
            _beforeClick = (_playing, _ended, Player.Position);
            _singleClick.Start();
        }
        else if (e.ClickCount == 2)
        {
            if (!_singleClick.IsEnabled && _beforeClick is { } previous)
            {
                // A slower double-click arrived after the first click took effect.
                SetPlaying(previous.Playing);
                if (!previous.Playing)
                {
                    Player.Position = previous.Position;
                    UpdatePosition(previous.Position);
                    _ended = previous.Ended;
                }
                PlayOverlay.BeginAnimation(OpacityProperty, null);
            }
            _beforeClick = null;
            FullscreenClick(sender, e);
        }
        e.Handled = true;
    }

    private void FullscreenClick(object sender, RoutedEventArgs e)
    {
        _singleClick.Stop();
        SpeedButton.IsChecked = false;
        if (_pip)
            ExitPip();
        HidePreview();
        _fullscreen.Toggle(this);
        Grid.SetRow(Header, _fullscreen.Active ? 1 : 0);
        Grid.SetRow(Footer, _fullscreen.Active ? 1 : 2);
        Header.Visibility = _fullscreen.Active ? Visibility.Collapsed : Visibility.Visible;
        Footer.Visibility = _fullscreen.Active || Player.Source == null ? Visibility.Collapsed : Visibility.Visible;
        Expand.Content = _fullscreen.Active ? "\uE73F" : "\uE740";
    }

    private void RevealControls(object sender, MouseEventArgs e)
    {
        if (_pip)
        {
            PipControls.Visibility = Visibility.Visible;
            _pipHide.Stop();
            _pipHide.Start();
            return;
        }
        if (!_fullscreen.Active || Mouse.Captured != null || SpeedPopup.IsOpen)
            return;
        double y = e.GetPosition(this).Y;
        Header.Visibility = y < 60 ? Visibility.Visible : Visibility.Collapsed;
        Footer.Visibility = Player.Source != null && LayoutRoot.ActualHeight - y < Footer.Height + 8 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.Left or Key.Right or Key.C)
        {
            if (e.Key == Key.C)
                CopyFrame(sender, e);
            else
                NavigateVideo(e.Key == Key.Left ? -1 : 1);
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.None)
            return;
        switch (e.Key)
        {
            case Key.P when !e.IsRepeat: TogglePip(sender, e); break;
            case Key.Escape when _pip: ExitPip(); break;
            case Key.F2 when !e.IsRepeat: RenameVideo(sender, e); break;
            case Key.I when !e.IsRepeat: ToggleInfo(sender, e); break;
            case Key.Space when !e.IsRepeat: PlayClick(sender, e); break;
            case Key.M when !e.IsRepeat: MuteClick(sender, e); break;
            case Key.Escape when _fullscreen.Active:
            case Key.F11 when !e.IsRepeat: FullscreenClick(sender, e); break;
            case Key.OemComma: StepFrame(-1); break;
            case Key.OemPeriod: StepFrame(1); break;
            case Key.Left when Timeline.IsEnabled: SkipBack(sender, e); break;
            case Key.Right when Timeline.IsEnabled: SkipForward(sender, e); break;
            default: return;
        }
        e.Handled = true;
    }

    private string? DroppedPath(DragEventArgs e) =>
        e.AllowedEffects.HasFlag(DragDropEffects.Copy) && e.Data.GetData(DataFormats.FileDrop) is string[] paths
            ? paths.FirstOrDefault(MediaFormats.Videos.Supports) : null;

    private void DragVideo(object sender, DragEventArgs e)
    {
        bool valid = DroppedPath(e) != null;
        DropHint.Visibility = valid ? Visibility.Visible : Visibility.Collapsed;
        e.Effects = valid ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void LeaveVideo(object sender, DragEventArgs e) => DropHint.Visibility = Visibility.Collapsed;

    private void DropVideo(object sender, DragEventArgs e)
    {
        DropHint.Visibility = Visibility.Collapsed;
        if (DroppedPath(e) is string path)
            OpenVideo(path);
        e.Handled = true;
    }
}
