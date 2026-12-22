using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ImageViewer;

public partial class MainWindow
{
    // Keep the selection in source pixels, independent of the window size.
    private Int32Rect _crop;
    private Int32Rect _initialCrop;
    private Point _cropStart;
    private (int X, int Y) _handle;
    private (bool Fit, double Zoom, Vector Offset) _previousView;

    private void CreateCropHandles()
    {
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        {
            if (x == 0 && y == 0)
                continue;

            Selection.Children.Add(new Border
            {
                Tag = (x, y),
                Background = Brushes.Transparent,
                HorizontalAlignment = x < 0 ? HorizontalAlignment.Left :
                    x > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
                VerticalAlignment = y < 0 ? VerticalAlignment.Top :
                    y > 0 ? VerticalAlignment.Bottom : VerticalAlignment.Stretch,
                Width = x == 0 ? double.NaN : 16,
                Height = y == 0 ? double.NaN : 16,
                Margin = new Thickness(x < 0 ? -8 : x == 0 ? 8 : 0, y < 0 ? -8 : y == 0 ? 8 : 0,
                                       x > 0 ? -8 : x == 0 ? 8 : 0, y > 0 ? -8 : y == 0 ? 8 : 0),
                Cursor = x == 0 ? Cursors.SizeNS : y == 0 ? Cursors.SizeWE :
                    x == y ? Cursors.SizeNWSE : Cursors.SizeNESW,
                Child = CreateGrip(x, y)
            });
        }
    }

    private static FrameworkElement CreateGrip(int x, int y)
    {
        if (x == 0 || y == 0)
            return new Border
            {
                IsHitTestVisible = false,
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Width = x == 0 ? 28 : 6,
                Height = y == 0 ? 28 : 6
            };

        // Line up the bend of the corner grip with the actual pixel boundary.
        var grip = new Canvas
        {
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(-x, -y)
        };
        var corner = Geometry.Parse("M8 20 V8 H20");
        corner.Freeze();
        foreach (var (color, thickness) in new[] { (Brushes.Black, 5), (Brushes.White, 3) })
            grip.Children.Add(new System.Windows.Shapes.Path
            {
                Data = corner,
                Stroke = color,
                StrokeThickness = thickness,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        return grip;
    }

    private void StartCrop(object sender, RoutedEventArgs e)
    {
        if (_image == null)
            return;

        _pendingNavigation = null;
        StopPicking();
        _previousView = (_fitToWindow, _zoom, _offset);
        int x = _image.PixelWidth / 10;
        int y = _image.PixelHeight / 10;
        _crop = new Int32Rect(x, y, _image.PixelWidth - 2 * x, _image.PixelHeight - 2 * y);
        Navigation.Visibility = Visibility.Collapsed;
        CropButton.IsEnabled = false;
        CommandManager.InvalidateRequerySuggested();
        ZoomControls.Visibility = Visibility.Collapsed;
        CropControls.Visibility = CropOverlay.Visibility = Visibility.Visible;
        FitImage();
    }

    private void UpdateCropOverlay()
    {
        double scale = _zoom / 100;
        ImageBounds.Rect = new Rect(_offset.X, _offset.Y, MainImage.Width, MainImage.Height);
        var rect = new Rect(_offset.X + _crop.X * scale, _offset.Y + _crop.Y * scale,
                            _crop.Width * scale, _crop.Height * scale);
        CropHole.Rect = rect;
        Canvas.SetLeft(Selection, rect.Left);
        Canvas.SetTop(Selection, rect.Top);
        Selection.Width = rect.Width;
        Selection.Height = rect.Height;
        CropSize.Text = $"{_crop.Width} × {_crop.Height} px";
    }

    private void Selection_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _handle = (e.OriginalSource as FrameworkElement)?.Tag is ValueTuple<int, int> edge ? edge : (0, 0);
        _cropStart = e.GetPosition(CropOverlay);
        _initialCrop = _crop;
        Selection.CaptureMouse();
    }

    private void Selection_MouseMove(object sender, MouseEventArgs e)
    {
        if (!Selection.IsMouseCaptured || _image == null)
            return;

        Vector delta = (e.GetPosition(CropOverlay) - _cropStart) / (_zoom / 100);
        bool move = _handle == (0, 0);
        var horizontal = AdjustAxis(_initialCrop.X, _initialCrop.Width, _image.PixelWidth,
                                    (int)Math.Round(delta.X), _handle.X, move);
        var vertical = AdjustAxis(_initialCrop.Y, _initialCrop.Height, _image.PixelHeight,
                                  (int)Math.Round(delta.Y), _handle.Y, move);
        _crop = new Int32Rect(horizontal.Start, vertical.Start, horizontal.Size, vertical.Size);
        UpdateCropOverlay();
    }

    private static (int Start, int Size) AdjustAxis(int start, int size, int limit, int delta, int edge, bool move)
    {
        if (move)
            return (Math.Clamp(start + delta, 0, limit - size), size);

        int end = start + size;
        if (edge < 0)
            start = Math.Clamp(start + delta, 0, end - 1);
        if (edge > 0)
            end = Math.Clamp(end + delta, start + 1, limit);
        return (start, end - start);
    }

    private void Selection_MouseUp(object sender, MouseButtonEventArgs e) => Selection.ReleaseMouseCapture();

    private void EndCrop()
    {
        Selection.ReleaseMouseCapture();
        CropControls.Visibility = CropOverlay.Visibility = Visibility.Collapsed;
        ZoomControls.Visibility = Visibility.Visible;
        Navigation.Visibility = _files.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        CropButton.IsEnabled = true;
        CommandManager.InvalidateRequerySuggested();
    }

    private void CancelCrop(object sender, RoutedEventArgs e)
    {
        EndCrop();
        if (_previousView.Fit)
            FitImage();
        else
        {
            _offset = _previousView.Offset;
            SetZoom(_previousView.Zoom, animate: false);
        }
    }

    private void ApplyCrop(object sender, RoutedEventArgs e)
    {
        ApplyEdit(new Edit(EditKind.Crop, _crop));
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (HandleViewingKey(e))
        {
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && _picker != null)
        {
            StopPicking();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.F11 || (e.Key == Key.Escape && _fullscreen && CropOverlay.Visibility != Visibility.Visible))
        {
            if (!e.IsRepeat)
                ToggleFullscreen();
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.I && _image != null)
        {
            ToggleInfo(sender, e);
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.F2 && _files.Length > 0)
        {
            RenameImage(sender, e);
            e.Handled = true;
            return;
        }
        if (CropOverlay.Visibility != Visibility.Visible)
        {
            if (_image != null && !e.IsRepeat && Keyboard.Modifiers == ModifierKeys.None &&
                e.Key is Key.R or Key.L or Key.H or Key.V or Key.P)
            {
                switch (e.Key)
                {
                    case Key.R: ApplyEdit(new Edit(EditKind.Right)); break;
                    case Key.L: ApplyEdit(new Edit(EditKind.Left)); break;
                    case Key.H: ApplyEdit(new Edit(EditKind.Horizontal)); break;
                    case Key.V: ApplyEdit(new Edit(EditKind.Vertical)); break;
                    case Key.P: TogglePicker(sender, e); break;
                }
                e.Handled = true;
                return;
            }

            if (_files.Length > 1 && Keyboard.Modifiers == ModifierKeys.None &&
                e.Key is Key.Left or Key.Right)
            {
                Navigate(e.Key == Key.Left ? -1 : 1);
                e.Handled = true;
            }
            return;
        }

        if (e.Key == Key.Escape)
            CancelCrop(sender, e);
        else if (e.Key == Key.Enter)
            ApplyCrop(sender, e);
        else
            return;

        e.Handled = true;
    }
}
