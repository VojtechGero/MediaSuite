using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ImageViewer;

public partial class MainWindow
{
    private readonly DispatcherTimer _slides = new() { Interval = TimeSpan.FromSeconds(5) };

    private void InitializeViewing()
    {
        _slides.Tick += (_, _) =>
        {
            if (_pendingNavigation == null && !ImageMenu.IsOpen && WindowState != WindowState.Minimized)
                Navigate(1);
        };
        Closed += (_, _) => _slides.Stop();
        Deactivated += (_, _) => HideOriginal();
        PreviewKeyUp += (_, e) =>
        {
            if (e.Key == Key.Space)
                HideOriginal();
        };
        PreviewMouseDown += (_, e) =>
        {
            HideOriginal();
            if (e.ChangedButton != MouseButton.Right)
                StopSlideshow();
        };
        PreviewMouseWheel += (_, _) => EndViewing();
        PreviewDragEnter += (_, _) => EndViewing();
        CommandManager.AddPreviewExecutedHandler(this, (_, _) => EndViewing());
    }

    private void EndViewing()
    {
        StopSlideshow();
        HideOriginal();
    }

    private void ToggleSlideshow(object sender, RoutedEventArgs e)
    {
        if (_slides.IsEnabled)
        {
            StopSlideshow();
            return;
        }
        if (_files.Length < 2 || CropOverlay.IsVisible)
            return;

        HideOriginal();
        StopPicking();
        _slides.Start();
        UpdateFileLabel();
    }

    private void StopSlideshow()
    {
        if (!_slides.IsEnabled)
            return;

        _slides.Stop();
        // Ignore an automatic load that was still decoding when the user stopped.
        _pendingNavigation = null;
        UpdateFileLabel();
    }

    private bool HandleViewingKey(KeyEventArgs e)
    {
        if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (!e.IsRepeat)
                ToggleSlideshow(this, e);
            return true;
        }

        if (e.Key == Key.Escape && _slides.IsEnabled)
        {
            StopSlideshow();
            return true;
        }

        if (e.Key != Key.F11)
            StopSlideshow();

        if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None && _history.Position > 0 &&
            !CropOverlay.IsVisible && _picker == null && Mouse.Captured == null)
        {
            if (!e.IsRepeat)
                ShowOriginal();
            return true;
        }

        HideOriginal();
        return false;
    }

    // Comparison never replaces the editing/export source or changes the zoom.
    private void ShowOriginal()
    {
        BeforeImage.Source = _preview ?? _original;
        BeforeView.Visibility = Visibility.Visible;
    }

    private void HideOriginal()
    {
        BeforeView.Visibility = Visibility.Collapsed;
        BeforeImage.Source = null;
    }
}
