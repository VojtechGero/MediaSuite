using Microsoft.Win32;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media.Imaging;

namespace ImageViewer;

public partial class MainWindow : Window
{
    private BitmapSource? _image;
    private Vector _offset;
    private Point? _dragStart;
    private Vector _dragOffset;
    private Point? _zoomAnchor;
    private bool _fitToWindow = true;
    private readonly DispatcherTimer _zoomTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _zoom = 100;
    private bool _settingSlider;

    public MainWindow()
    {
        InitializeComponent();
        WindowTheme.Apply(this);
        CreateCropHandles();
        InitializeViewing();
        Loaded += OpenStartupImage;
        _zoomTimer.Tick += AnimateZoom;
        Closed += (_, _) => { _zoomTimer.Stop(); _download?.Cancel(); _pendingNavigation = null; };
    }

    private void OpenStartupImage(object sender, RoutedEventArgs e)
    {
        Loaded -= OpenStartupImage;
        if (Environment.GetCommandLineArgs() is [_, string path, ..] && MediaFormats.Images.Supports(path))
            TryOpenFile(path);
    }

    private void OpenImage(object sender, ExecutedRoutedEventArgs e)
    {
        _pendingNavigation = null;
        var dialog = new OpenFileDialog
        {
            Title = "Select a picture",
            Filter = MediaFormats.Images.Filter
        };
        if (dialog.ShowDialog(this) == true)
            TryOpenFile(dialog.FileName);
    }

    private void TryOpenFile(string path)
    {
        try
        {
            OpenFile(Path.GetFullPath(path));
        }
        catch (Exception ex) when (IsImageError(ex))
        {
            MessageBox.Show(this, ex.Message, "Cannot open image", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static bool IsImageError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException
            or ExternalException or ArgumentException;

    private static BitmapSource DecodeImage(Stream stream) => ImageFormats.Decode(stream);

    private void PasteImage(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        try
        {
            var data = Clipboard.GetDataObject();
            if (data != null && TryPasteImage(data))
                return;

            MessageBox.Show(this, "Copy an image or an image file first.", "Paste image",
                            MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) when (IsImageError(ex))
        {
            MessageBox.Show(this, ex.Message, "Cannot paste image", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool TryPasteImage(IDataObject data)
    {
        // Prefer PNG to preserve transparency when both formats are available.
        if (data.GetData("PNG") is Stream png)
        {
            using (png)
            {
                if (png.CanSeek)
                    png.Position = 0;
                OpenClipboardImage(DecodeImage(png));
            }
        }
        else if (data.GetData(DataFormats.Bitmap) is BitmapSource bitmap)
        {
            OpenClipboardImage(bitmap);
        }
        else if (data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
        {
            OpenFile(paths[0]);
        }
        else
        {
            return false;
        }

        return true;
    }

    private void ShowImage(BitmapSource image)
    {
        _pendingNavigation = null;
        _download?.Cancel();
        HideOriginal();
        StopPicking();
        Viewport.ReleaseMouseCapture();
        EndCrop();
        _image = image;
        MainImage.Source = ReferenceEquals(image, _original) && _preview != null ? _preview : image;
        InfoButton.IsEnabled = CropButton.IsEnabled = ZoomControls.IsEnabled = true;
        RefreshInfo();
        EmptyState.Visibility = Visibility.Collapsed;
        FileActions.Visibility = Visibility.Visible;
        if (!_fullscreen)
            BottomBar.Visibility = Visibility.Visible;
        UpdateFileLabel();
        FitImage();
        CommandManager.InvalidateRequerySuggested();
    }

    private void BarSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Keep every tool and a usable zoom slider at the minimum window width.
        CropLabel.Visibility = ResizeLabel.Visibility = PickLabel.Visibility =
            e.NewSize.Width >= 800 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Fit_Click(object sender, RoutedEventArgs e) => FitImage(animate: true);

    private void ActualSize_Click(object sender, RoutedEventArgs e) => SetZoom(100);

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetZoom(ZoomSlider.Value / 1.1);

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetZoom(ZoomSlider.Value * 1.1);

    // The slider tracks the requested zoom while the image follows it smoothly.
    private void SetZoom(double target, Point? anchor = null, bool fit = false, bool animate = true)
    {
        _fitToWindow = fit;
        _zoomAnchor = anchor;
        _settingSlider = true;
        ZoomSlider.Value = Math.Clamp(target, ZoomSlider.Minimum, ZoomSlider.Maximum);
        _settingSlider = false;
        EnsureZoomResolution(ZoomSlider.Value);
        if (animate && _zoom != ZoomSlider.Value)
        {
            _zoomTimer.Start();
            return;
        }

        _zoomTimer.Stop();
        _zoom = ZoomSlider.Value;
        UpdateImage();
    }

    private void AnimateZoom(object? sender, EventArgs e)
    {
        double remaining = ZoomSlider.Value - _zoom;
        bool finished = Math.Abs(remaining) < 0.0005 * ZoomSlider.Value;
        double previous = _zoom;
        _zoom = finished ? ZoomSlider.Value : _zoom + remaining * 0.28;
        Point anchor = _zoomAnchor ?? new Point(Viewport.ActualWidth / 2, Viewport.ActualHeight / 2);
        _offset += ((Vector)anchor - _offset) * (1 - _zoom / previous);
        UpdateImage();
        if (_dragStart.HasValue)
        {
            _dragStart = Mouse.GetPosition(Viewport);
            _dragOffset = _offset;
        }
        if (finished)
            _zoomTimer.Stop();
    }

    private void FitImage(bool animate = false)
    {
        if (_image == null || Viewport.ActualWidth <= 0 || Viewport.ActualHeight <= 0)
            return;

        double fit = 100 * Math.Min(Viewport.ActualWidth / _image.PixelWidth,
                                    Viewport.ActualHeight / _image.PixelHeight);
        ZoomSlider.Minimum = Math.Min(1, fit);
        SetZoom(fit, fit: true, animate: animate);
    }
    private bool CanPan => _image != null &&
        (MainImage.Width > Viewport.ActualWidth || MainImage.Height > Viewport.ActualHeight);

    private void UpdateImage()
    {
        if (_image == null)
            return;

        double scale = _zoom / 100;
        ZoomLabel.Text = _zoom < 1 ? $"{_zoom:0.##}%" : $"{_zoom:0}%";
        MainImage.Width = _image.PixelWidth * scale;
        MainImage.Height = _image.PixelHeight * scale;
        _offset.X = Constrain(_offset.X, Viewport.ActualWidth - MainImage.Width);
        _offset.Y = Constrain(_offset.Y, Viewport.ActualHeight - MainImage.Height);
        System.Windows.Controls.Canvas.SetLeft(MainImage, _offset.X);
        System.Windows.Controls.Canvas.SetTop(MainImage, _offset.Y);
        if (CropOverlay.Visibility == Visibility.Visible)
            UpdateCropOverlay();
        Viewport.Cursor = _picker != null ? Cursors.Cross : _dragStart.HasValue ? Cursors.SizeAll :
            CanPan ? Cursors.Hand : Cursors.Arrow;
    }

    private static double Constrain(double offset, double space) =>
        space >= 0 ? space / 2 : Math.Clamp(offset, space, 0);

    private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_fitToWindow)
        {
            FitImage();
            return;
        }

        _offset += new Vector(e.NewSize.Width - e.PreviousSize.Width,
                              e.NewSize.Height - e.PreviousSize.Height) / 2;
        UpdateImage();
    }

    private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_image == null)
            return;

        SetZoom(ZoomSlider.Value * Math.Pow(1.15, e.Delta / 120.0), e.GetPosition(Viewport));
        e.Handled = true;
    }

    private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_settingSlider && _image != null)
            SetZoom(e.NewValue);
    }

    private void Viewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_picker != null)
        {
            PickPixel(e.GetPosition(Viewport), true);
            e.Handled = true;
            return;
        }
        if (e.ClickCount == 2 && _image != null)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (!CanPan || !Viewport.CaptureMouse())
            return;

        _dragStart = e.GetPosition(Viewport);
        _dragOffset = _offset;
        Viewport.Cursor = Cursors.SizeAll;
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (_picker != null)
            PickPixel(e.GetPosition(Viewport), false);
        else if (_dragStart is Point start)
        {
            _offset = _dragOffset + (e.GetPosition(Viewport) - start);
            UpdateImage();
        }
    }

    private void Viewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        Viewport.ReleaseMouseCapture();

    private void Viewport_LostMouseCapture(object sender, MouseEventArgs e)
    {
        _dragStart = null;
        UpdateImage();
    }
}
