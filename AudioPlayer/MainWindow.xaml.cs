using MediaSuite.Core;
using MediaSuite.UI;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Player = Windows.Media.Playback.MediaPlayer;

namespace AudioPlayer;

public partial class MainWindow : Window
{
    sealed class Track(int number, string path)
    {
        public int Number { get; } = number;
        public string Path { get; } = path;
        public string? DurationText { get; set; }
        public string Extension => System.IO.Path.GetExtension(Path).TrimStart('.').ToUpperInvariant();
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
    }

    enum Loop { Off, All, One }

    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly List<int> order = [];
    readonly SemaphoreSlim durationReads = new(2);
    Player? player;
    MediaSource? source;
    CancellationTokenSource? loading;
    int request;
    bool shuffle;
    Loop repeat;
    double lastVolume = .55;
    double playbackRate = 1;
    Rect normalBounds;
    WindowState normalState;

    public MainWindow()
    {
        InitializeComponent();
        WindowTheme.Apply(this);
        PreviewMouseDown += (_, _) =>
        {
            if (RatePanel.IsVisible && !RatePanel.IsMouseOver && !Speed.IsMouseOver)
                RatePanel.Visibility = Visibility.Collapsed;
        };
        Deactivated += (_, _) => RatePanel.Visibility = Visibility.Collapsed;
        visualTimer.Tick += (_, _) => RenderVisual();
        StateChanged += (_, _) => UpdateVisualState();
        Volume.Value = PlaybackVolume.Load("AudioPlayer", Volume.Value);
        Loaded += (_, _) => OpenFiles(Environment.GetCommandLineArgs().Skip(1).ToArray());
        Closed += (_, _) =>
        {
            request++;
            ReleaseTrack();
            PlaybackVolume.Save("AudioPlayer", Volume.Value);
        };
        Wave.Seek += fraction => SeekTo(fraction * Length);
        timer.Tick += (_, _) => UpdateTime();
    }

    void Browse(object sender, ExecutedRoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = MediaFormats.Audio.Filter, Multiselect = true };
        if (dialog.ShowDialog(this) == true) OpenFiles(dialog.FileNames);
    }

    static string[] GetPaths(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) as string[] ?? [];

    void DragFiles(object sender, DragEventArgs e)
    {
        bool ok = GetPaths(e).Any(p => MediaFormats.Audio.Supports(p) || Directory.Exists(p));
        DropHint.Visibility = ok ? Visibility.Visible : Visibility.Collapsed;
        e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void DragLeft(object sender, DragEventArgs e) => DropHint.Visibility = Visibility.Collapsed;

    void DropFiles(object sender, DragEventArgs e)
    {
        DragLeft(sender, e);
        OpenFiles(GetPaths(e));
        e.Handled = true;
    }

    static string[] InFolder(string folder) => Directory.EnumerateFiles(folder)
        .Where(MediaFormats.Audio.Supports).Order(StringComparer.OrdinalIgnoreCase).ToArray();

    async void OpenFiles(string[] paths)
    {
        if (paths.Length == 0) return;
        int id = ++request;
        try
        {
            var files = await Task.Run(() =>
            {
                var result = new List<string>();
                foreach (string input in paths)
                {
                    string path = Path.GetFullPath(input);
                    if (Directory.Exists(path)) result.AddRange(InFolder(path));
                    else if (MediaFormats.Audio.Supports(path) && File.Exists(path))
                    {
                        if (paths.Length == 1)
                        {
                            try { return InFolder(Path.GetDirectoryName(path)!); }
                            catch (UnauthorizedAccessException) { }
                        }
                        result.Add(path);
                    }
                }
                return result.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            });
            if (request != id) return;
            if (files.Length == 0) { Error("No supported audio files found."); return; }
            Queue.SelectedIndex = -1;
            Queue.ItemsSource = files.Select((path, i) => new Track(i + 1, path)).ToArray();
            Empty.Visibility = Visibility.Collapsed;
            Count.Text = files.Length == 1 ? "1 track" : $"{files.Length} tracks";
            int index = Array.FindIndex(files, x => x.Equals(Path.GetFullPath(paths[0]), StringComparison.OrdinalIgnoreCase));
            order.Clear();
            Queue.SelectedIndex = Math.Max(0, index);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (id == request) Error(ex.Message);
        }
    }

    // Only read durations on demand for visible, recycled rows. The shell can be slow on remote drives.
    void DurationLoaded(object sender, RoutedEventArgs e) => LoadDuration((TextBlock)sender);
    void DurationChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBlock { IsLoaded: true } label) LoadDuration(label);
    }

    async void LoadDuration(TextBlock label)
    {
        if (label.DataContext is not Track track) return;
        label.Text = track.DurationText ?? track.Extension;
        if (track.DurationText != null) return;
        await Task.Delay(150);
        if (!label.IsLoaded || !ReferenceEquals(label.DataContext, track)) return;
        await durationReads.WaitAsync();
        try
        {
            if (!label.IsLoaded || !ReferenceEquals(label.DataContext, track)) return;
            var file = await StorageFile.GetFileFromPathAsync(track.Path);
            var properties = await file.Properties.GetMusicPropertiesAsync();
            if (properties.Duration > TimeSpan.Zero)
                track.DurationText = Clock(properties.Duration.TotalSeconds);
            if (ReferenceEquals(label.DataContext, track) && track.DurationText != null)
                label.Text = track.DurationText;
        }
        catch (Exception) { /* Keep the format if the shell cannot read a duration. */ }
        finally { durationReads.Release(); }
    }

    void ReleaseTrack()
    {
        VisualButton.IsEnabled = false;
        StopAnalysis();
        Probe.Visibility = Visibility.Collapsed;
        timer.Stop();
        loading?.Cancel();
        loading?.Dispose();
        loading = null;
        var old = player;
        player = null;
        old?.Dispose();
        source?.Dispose();
        source = null;
    }

    void SelectedTrack(object sender, SelectionChangedEventArgs e)
    {
        if (Queue.SelectedItem is Track track) PlayTrack(track);
    }

    void PlayTrack(Track track)
    {
        if (order.Count == 0) ResetOrder();
        if (Wave.IsMouseCaptured) Wave.ReleaseMouseCapture();
        Queue.ScrollIntoView(track);
        ReleaseTrack();
        Status.Visibility = Visibility.Collapsed;
        Cover.Image = null;
        Header.Text = Path.GetFileName(track.Path);
        TrackName.Text = track.Name;
        IndexLabel.Text = $"Track {track.Number} of {Queue.Items.Count}";
        Title = track.Name + " — AudioPlayer";
        Artist.Text = Album.Text = "";
        Format.Text = track.Extension;
        Wave.SetPeaks([]);
        Wave.Progress = 0;
        Elapsed.Text = Duration.Text = "00:00";
        try
        {
            loading = new();
            var current = player = new Player { Volume = Volume.Value };
            current.MediaOpened += (_, _) => Dispatcher.InvokeAsync(() =>
            {
                if (current == player) ApplyRate();
            });
            current.MediaEnded += (_, _) => Dispatcher.InvokeAsync(() =>
            {
                if (current == player) Advance(1, true);
            });
            current.MediaFailed += (_, _) => Dispatcher.InvokeAsync(() =>
            {
                if (current == player) Failed();
            });
            current.CommandManager.NextReceived += (_, args) =>
            {
                args.Handled = true;
                Dispatcher.InvokeAsync(() => { if (current == player) Advance(1); });
            };
            current.CommandManager.PreviousReceived += (_, args) =>
            {
                args.Handled = true;
                Dispatcher.InvokeAsync(() => { if (current == player) Advance(-1); });
            };
            current.CommandManager.NextBehavior.EnablingRule = MediaCommandEnablingRule.Always;
            current.CommandManager.PreviousBehavior.EnablingRule = MediaCommandEnablingRule.Always;
            source = MediaSource.CreateFromUri(new Uri(track.Path));
            current.Source = source;
            current.Play();
            VisualButton.IsEnabled = true;
            UpdateVisualState();
            timer.Start();
            _ = ReadTags(track.Path, loading.Token);
            _ = Analyze(track.Path, loading.Token);
        }
        catch (Exception) { Failed(); }
    }

    void Error(string message)
    {
        if (Topmost && Height < 265) Height = 265;
        Status.Text = message;
        Status.Visibility = Visibility.Visible;
    }

    void Failed()
    {
        ReleaseTrack();
        visualEnabled = false;
        UpdateVisualState();
        Play.Content = "\uE768";
        Error("Could not play this file. Check the file and installed Windows codecs.");
    }

    async Task ReadTags(string path, CancellationToken token)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var tags = await file.Properties.GetMusicPropertiesAsync();
            if (token.IsCancellationRequested) return;
            if (!string.IsNullOrWhiteSpace(tags.Title)) TrackName.Text = tags.Title;
            Artist.Text = tags.Artist;
            Album.Text = tags.Album;
            if (tags.Bitrate > 0) Format.Text += $"   ·   {tags.Bitrate / 1000} kbps";
            using var thumb = await file.GetThumbnailAsync(ThumbnailMode.MusicView, 512);
            if (token.IsCancellationRequested || thumb?.Type != ThumbnailType.Image) return;
            var artwork = await Task.Run(() =>
            {
                using var stream = thumb.AsStreamForRead();
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 512;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
            }, token);
            if (!token.IsCancellationRequested) Cover.Image = artwork;
        }
        catch (Exception) { /* Tags and artwork are optional. */ }
    }

    async Task Analyze(string path, CancellationToken token)
    {
        try
        {
            // Don't decode the entire song when the user is skipping through the queue.
            await Task.Delay(250, token);
            var peaks = await Task.Run(() => Waveform.Analyze(path, token), token);
            if (!token.IsCancellationRequested) Wave.SetPeaks(peaks);
        }
        catch (Exception) { /* Keep the seek bar if waveform decoding is unavailable. */ }
    }

    double Length => player?.PlaybackSession.NaturalDuration.TotalSeconds ?? 0;
    double Position => player?.PlaybackSession.Position.TotalSeconds ?? 0;
    static string Clock(double seconds) => TimeSpan.FromSeconds(seconds).ToString(seconds >= 3600 ? @"h\:mm\:ss" : @"mm\:ss");

    void UpdateTime()
    {
        if (WindowState == WindowState.Minimized || visualFull.Active) return;
        double length = Length;
        Wave.Progress = length > 0 ? Position / length : 0;
        var elapsed = Clock(Wave.Progress * length);
        var duration = Clock(length);
        if (Elapsed.Text != elapsed) Elapsed.Text = elapsed;
        if (Duration.Text != duration) Duration.Text = duration;
        bool playing = player?.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;
        string icon = playing ? "\uE769" : "\uE768";
        if (Equals(Play.Content, icon)) return;
        Play.Content = icon;
        Play.ToolTip = playing ? "Pause (Space)" : "Play (Space)";
    }

    void PreviewSeek(object sender, MouseEventArgs e)
    {
        double length = Length;
        if (length <= 0 || Wave.ActualWidth <= 0 || !Wave.IsMouseOver) return;
        double x = Math.Clamp(e.GetPosition(Wave).X, 0, Wave.ActualWidth);
        ProbeTime.Text = Clock(length * x / Wave.ActualWidth);
        ProbePosition.X = x - Probe.Width / 2;
        Probe.Visibility = Visibility.Visible;
    }

    void HideSeekTime(object sender, MouseEventArgs e) => Probe.Visibility = Visibility.Collapsed;

    void SeekTo(double seconds)
    {
        if (player?.PlaybackSession.CanSeek == true && Length > 0)
            player.PlaybackSession.Position = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, Length));
    }

    void TogglePlay(object sender, RoutedEventArgs e)
    {
        if (player == null)
        {
            if (Queue.SelectedItem is Track track) PlayTrack(track);
            else ApplicationCommands.Open.Execute(null, this);
        }
        else if (player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing) player.Pause();
        else player.Play();
    }

    void ResetOrder()
    {
        order.Clear();
        var indices = Enumerable.Range(0, Queue.Items.Count);
        if (shuffle && Queue.SelectedIndex >= 0)
        {
            order.Add(Queue.SelectedIndex);
            indices = indices.Where(i => i != Queue.SelectedIndex).Shuffle();
        }
        order.AddRange(indices);
    }

    void Advance(int direction, bool ended = false)
    {
        if (order.Count == 0) return;
        int next = order.IndexOf(Queue.SelectedIndex) + direction;
        if (ended && repeat == Loop.Off && next == order.Count)
        {
            player?.Pause();
            SeekTo(0);
            return;
        }
        int index = ended && repeat == Loop.One ? Queue.SelectedIndex : order[(next + order.Count) % order.Count];
        if (index != Queue.SelectedIndex) Queue.SelectedIndex = index;
        else { SeekTo(0); player?.Play(); }
    }

    void Previous(object sender, RoutedEventArgs e) => Advance(-1);
    void Next(object sender, RoutedEventArgs e) => Advance(1);

    void ShufflePlay(object sender, RoutedEventArgs e)
    {
        int count = Queue.Items.Count;
        if (count == 0) return;
        if (repeat == Loop.One) ToggleRepeat(sender, e);
        if (!shuffle) ToggleShuffle(sender, e);
        if (count == 1) PlayTrack((Track)Queue.Items[0]);
        else Queue.SelectedIndex = (Queue.SelectedIndex + Random.Shared.Next(1, count)) % count;
        ResetOrder();
    }

    void ShowRateMenu(object sender, RoutedEventArgs e)
    {
        if (RatePanel.IsVisible)
        {
            RatePanel.Visibility = Visibility.Collapsed;
            return;
        }
        RatePanel.Visibility = Visibility.Visible;
        foreach (Button option in RateChoices.Children)
        {
            bool selected = Equals(option.Content, Speed.Content);
            option.Foreground = selected ? Play.Background : Brushes.White;
            if (selected) option.Focus();
        }
    }

    void ChangeRate(object sender, RoutedEventArgs e)
    {
        var option = (Button)sender;
        playbackRate = double.Parse((string)option.Tag, System.Globalization.CultureInfo.InvariantCulture);
        Speed.Content = option.Content;
        RatePanel.Visibility = Visibility.Collapsed;
        Speed.Focus();
        ApplyRate();
    }

    void ApplyRate()
    {
        if (player == null) return;
        try { player.PlaybackSession.PlaybackRate = playbackRate; }
        catch (Exception)
        {
            playbackRate = 1;
            Speed.Content = "1×";
            Error("Playback speed is unavailable for this track.");
        }
    }

    void ToggleShuffle(object sender, RoutedEventArgs e)
    {
        shuffle = !shuffle;
        ResetOrder();
        Shuffle.Foreground = shuffle ? Play.Background : Brushes.White;
        Shuffle.ToolTip = shuffle ? "Shuffle on (S)" : "Shuffle off (S)";
    }

    void ToggleRepeat(object sender, RoutedEventArgs e)
    {
        repeat = (Loop)(((int)repeat + 1) % 3);
        Repeat.Foreground = repeat == Loop.Off ? Brushes.White : Play.Background;
        Repeat.Content = repeat == Loop.One ? "\uE8ED" : "\uE8EE";
        Repeat.ToolTip = $"Repeat {repeat} (R)";
    }

    void VolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (player != null) player.Volume = e.NewValue;
        Speaker.Content = e.NewValue == 0 ? "\uE74F" : "\uE767";
        Speaker.ToolTip = $"Volume {e.NewValue:P0} (M)";
    }

    void Mute(object sender, RoutedEventArgs e)
    {
        if (Volume.Value == 0) Volume.Value = lastVolume;
        else { lastVolume = Volume.Value; Volume.Value = 0; }
    }

    void VolumeWheel(object sender, MouseWheelEventArgs e)
    {
        if (Queue.IsMouseOver) return;
        Volume.Value = Math.Clamp(Volume.Value + .05 * Math.Sign(e.Delta), 0, 1);
        e.Handled = true;
    }

    void ToggleMini(object sender, RoutedEventArgs e)
    {
        RatePanel.Visibility = Visibility.Collapsed;
        if (visualFull.Active) ExpandVisualizer(sender, e);
        bool mini = !Topmost;
        if (mini)
        {
            normalBounds = RestoreBounds;
            normalState = WindowState;
            WindowState = WindowState.Normal;
        }
        Topmost = mini;
        UpdateVisualState();
        Mini.ToolTip = mini ? "Restore player (Esc)" : "Mini player (P)";
        Body.Visibility = PlaybackOptions.Visibility = VolumePanel.Visibility = mini ? Visibility.Collapsed : Visibility.Visible;
        Wave.Height = mini ? 32 : 48;
        SeekBar.Margin = new Thickness(0, 0, 0, mini ? 4 : 16);
        Footer.Padding = new Thickness(mini ? 12 : 16);
        MinWidth = mini ? 350 : 680;
        MinHeight = mini ? 216 : 525;
        Width = mini ? 410 : normalBounds.Width;
        Height = mini ? (Status.IsVisible ? 265 : 216) : normalBounds.Height;
        if (!mini)
        {
            Left = normalBounds.Left;
            Top = normalBounds.Top;
            WindowState = normalState;
        }
    }

    void KeyPressed(object sender, KeyEventArgs e)
    {
        if (RatePanel.IsVisible)
        {
            if (e.Key is Key.Tab or Key.Up or Key.Down or Key.Enter or Key.Space) return;
            RatePanel.Visibility = Visibility.Collapsed;
            Speed.Focus();
            if (e.Key == Key.Escape) { e.Handled = true; return; }
        }
        if (Keyboard.Modifiers != ModifierKeys.None &&
            !(Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.Left or Key.Right))
            return;

        if (e.IsRepeat && e.Key is Key.S or Key.R or Key.M or Key.Space or Key.P or Key.Tab)
        {
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.V when !e.IsRepeat && !Topmost: ToggleVisualizer(sender, e); break;
            case Key.Tab when visualEnabled && !Topmost: NextEffect(sender, e); break;
            case Key.F11 when !e.IsRepeat && visualEnabled && !Topmost: ExpandVisualizer(sender, e); break;
            case Key.Escape when visualFull.Active: ExpandVisualizer(sender, e); break;
            case Key.Escape when visualEnabled && !Topmost: ToggleVisualizer(sender, e); break;
            case Key.Space: TogglePlay(sender, e); break;
            case Key.Left:
            case Key.Right:
                int direction = e.Key == Key.Left ? -1 : 1;
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) Advance(direction);
                else SeekTo(Position + direction * 5);
                break;
            case Key.M: Mute(sender, e); break;
            case Key.S: ToggleShuffle(sender, e); break;
            case Key.R: ToggleRepeat(sender, e); break;
            case Key.P:
            case Key.Escape when Topmost: ToggleMini(sender, e); break;
            default: return;
        }
        e.Handled = true;
    }
}
