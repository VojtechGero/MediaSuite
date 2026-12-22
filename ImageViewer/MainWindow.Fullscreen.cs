using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ImageViewer;

public partial class MainWindow
{
    private bool _fullscreen;
    private readonly Fullscreen _screen = new();
    private bool? _previousHeader;
    private const double RevealDistance = 16;

    private void ToggleFullscreen()
    {
        _screen.Toggle(this);
        SetFullscreenLayout(_screen.Active);
    }

    private void SetFullscreenLayout(bool fullscreen)
    {
        _fullscreen = fullscreen;
        UpdateArrows(new Point(-1, -1));
        // Put both bars in the image row so revealing them never changes the zoom.
        Grid.SetRow(TopBar, fullscreen ? 1 : 0);
        Grid.SetRow(BottomBar, fullscreen ? 1 : 2);
        if (fullscreen)
        {
            _previousHeader = ShowHeader.IsChecked;
            ShowHeader.IsChecked = true;
        }
        else
        {
            ShowHeader.IsChecked = _previousHeader;
        }
        ShowHeader.Visibility = fullscreen ? Visibility.Collapsed : Visibility.Visible;
        TopBar.RenderTransform = BottomBar.RenderTransform = Transform.Identity;
        TopBar.SetCurrentValue(VisibilityProperty, fullscreen || _previousHeader != true
            ? Visibility.Collapsed : Visibility.Visible);
        BottomBar.Visibility = fullscreen || _image == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (Mouse.Captured != null)
            return;

        UpdateArrows(e.GetPosition(Viewport));
        if (_fullscreen)
            UpdateBars(e.GetPosition(LayoutRoot).Y);
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        UpdateArrows(new Point(-1, -1));
        if (_fullscreen && Mouse.Captured == null)
            UpdateBars(double.NaN);
    }

    private void UpdateArrows(Point cursor)
    {
        const double edgeWidth = 64;
        bool inside = Navigation.Visibility == Visibility.Visible &&
                      cursor.Y >= 0 && cursor.Y <= Viewport.ActualHeight &&
                      cursor.X >= 0 && cursor.X <= Viewport.ActualWidth;
        PreviousArrow.Visibility = inside && cursor.X <= edgeWidth ? Visibility.Visible : Visibility.Collapsed;
        NextArrow.Visibility = inside && cursor.X >= Viewport.ActualWidth - edgeWidth ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateBars(double y)
    {
        RevealBar(TopBar, y, -1);
        RevealBar(BottomBar, LayoutRoot.ActualHeight - y, 1);
    }

    private static void RevealBar(FrameworkElement bar, double distance, int direction)
    {
        bool visible = bar.Visibility == Visibility.Visible;
        bool reveal = distance <= (visible ? Math.Max(60, bar.ActualHeight + 8) : RevealDistance);
        if (reveal == visible)
            return;

        bar.SetCurrentValue(VisibilityProperty, reveal ? Visibility.Visible : Visibility.Collapsed);
        if (reveal)
        {
            var slide = new TranslateTransform();
            bar.RenderTransform = slide;
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(
                direction * 48, 0, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
        }
    }
}
