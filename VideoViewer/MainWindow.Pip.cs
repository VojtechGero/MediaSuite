using System.Windows;
using System.Windows.Threading;

namespace VideoViewer;

public partial class MainWindow
{
    private readonly DispatcherTimer _pipHide = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _pip;
    private WindowState _savedState;
    private Rect _savedBounds;
    private Visibility _savedInfo;
    private Size _savedMinimum;

    private void TogglePip(object sender, RoutedEventArgs e)
    {
        if (_pip)
        {
            ExitPip();
            return;
        }
        if (!PlayButton.IsEnabled || Timeline.IsMouseCaptured)
            return;
        if (_fullscreen.Active)
            FullscreenClick(sender, e);

        _singleClick.Stop();
        ClosePreview();
        SpeedButton.IsChecked = false;
        _savedState = WindowState;
        _savedBounds = RestoreBounds;
        _savedMinimum = new Size(MinWidth, MinHeight);
        _savedInfo = InfoPanel.Visibility;
        var corner = PointToScreen(new Point(ActualWidth, ActualHeight));
        var anchor = PresentationSource.FromVisual(this)!.CompositionTarget.TransformFromDevice.Transform(corner);
        _pip = true;
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.ToolWindow;
        Header.Visibility = Footer.Visibility = InfoPanel.Visibility = Visibility.Collapsed;
        Title = FileName.Text;
        MinWidth = 250;
        MinHeight = 160;
        double ratio = Player.NaturalVideoWidth > 0 && Player.NaturalVideoHeight > 0
            ? (double)Player.NaturalVideoWidth / Player.NaturalVideoHeight : 16d / 9;
        Width = Math.Clamp(420 * ratio, 260, 440);
        Height = Math.Clamp(Width / ratio + 30, 180, 480);
        Left = anchor.X - Width - 12;
        Top = anchor.Y - Height - 12;
        Topmost = true;
        PipControls.Visibility = Visibility.Visible;
        _pipHide.Start();
    }

    private void HidePipControls()
    {
        if (PipControls.IsMouseOver)
            return;
        _pipHide.Stop();
        PipControls.Visibility = Visibility.Collapsed;
    }

    private void ExitPip()
    {
        _pipHide.Stop();
        PipControls.Visibility = Visibility.Collapsed;
        _pip = false;
        Topmost = false;
        Title = "VideoViewer";
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.SingleBorderWindow;
        MinWidth = _savedMinimum.Width;
        MinHeight = _savedMinimum.Height;
        Left = _savedBounds.Left;
        Top = _savedBounds.Top;
        Width = _savedBounds.Width;
        Height = _savedBounds.Height;
        Header.Visibility = Footer.Visibility = Visibility.Visible;
        InfoPanel.Visibility = _savedInfo;
        WindowState = _savedState;
        RefreshInfo();
    }
}
