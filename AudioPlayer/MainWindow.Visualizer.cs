using MediaSuite.UI;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Media.Playback;

namespace AudioPlayer;

public partial class MainWindow
{
    readonly DispatcherTimer visualTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
    readonly Fullscreen visualFull = new();
    TrackSpectrum? spectrum;
    bool visualEnabled, changingScreen;
    double lastPosition = -1;
    int stillFrames;

    void ToggleVisualizer(object sender, RoutedEventArgs e)
    {
        if (player == null) return;
        visualEnabled = !visualEnabled;
        UpdateVisualState();
    }

    void NextEffect(object sender, RoutedEventArgs e)
    {
        Lights.Mode = (VisualMode)(((int)Lights.Mode + 1) % 3);
        EffectButton.Content = Lights.Mode.ToString();
        Lights.InvalidateVisual();
    }

    void VisualClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) ExpandVisualizer(sender, e);
    }

    void ExpandVisualizer(object sender, RoutedEventArgs e)
    {
        RatePanel.Visibility = Visibility.Collapsed;
        changingScreen = true;
        try { visualFull.Toggle(this); }
        finally { changingScreen = false; }
        HeaderBar.Visibility = Footer.Visibility = VisualTools.Visibility =
            visualFull.Active ? Visibility.Collapsed : Visibility.Visible;
    }

    void UpdateVisualState()
    {
        if (changingScreen) return;
        if (!visualEnabled && visualFull.Active) ExpandVisualizer(this, new RoutedEventArgs());
        bool active = visualEnabled && !Topmost && player != null;
        // WPF can redraw covered vectors when the foreground changes.
        Body.Visibility = Topmost ? Visibility.Collapsed : active ? Visibility.Hidden : Visibility.Visible;
        LightShow.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        VisualButton.Foreground = (Brush)FindResource(active ? "MediaAccent" : "Secondary");
        if (!active || WindowState == WindowState.Minimized)
        {
            StopAnalysis();
            return;
        }
        if (Queue.SelectedItem is Track track)
        {
            spectrum ??= new TrackSpectrum(track.Path);
            visualTimer.Start();
        }
    }

    void StopAnalysis()
    {
        visualTimer.Stop();
        spectrum?.Dispose();
        spectrum = null;
        lastPosition = -1;
        stillFrames = 0;
    }

    void RenderVisual()
    {
        if (spectrum == null || player == null) return;
        if (spectrum.Unavailable)
        {
            visualEnabled = false;
            UpdateVisualState();
            Error("Visualization unavailable for this format.");
            return;
        }
        double position = Position;
        // Allow a paused seek to fetch and settle, then stop redrawing.
        if (position == lastPosition && player.PlaybackSession.PlaybackState != MediaPlaybackState.Playing)
        {
            if (++stillFrames > 12) return;
        }
        else stillFrames = 0;
        lastPosition = position;
        Lights.Update(spectrum, position);
    }
}
