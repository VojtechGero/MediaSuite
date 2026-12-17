using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace ImageViewer;

public partial class MainWindow
{
    private BitmapSource? _original;
    private BitmapSource? _preview;
    private byte[]? _encoded;
    private BitmapSource? _upgrading;

    private async void EnsureZoomResolution(double percent)
    {
        if (_preview == null || _encoded == null || _image == null || _image != _original || _upgrading == _image)
            return;

        double dpi = System.Windows.Media.VisualTreeHelper.GetDpi(Viewport).DpiScaleX;
        if (_image.PixelWidth * percent / 100 * dpi <= _preview.PixelWidth)
            return;

        // Start at the requested zoom, while the animation is still showing the preview.
        var original = _image;
        var bytes = _encoded;
        _upgrading = original;
        try
        {
            var full = await Task.Run(() =>
            {
                using var stream = new MemoryStream(bytes, false);
                return ImageFormats.PrepareForDisplay(DecodeImage(stream));
            });
            if (_image == original)
            {
                MainImage.Source = _original = _image = full;
                _preview = null;
                _encoded = null;
            }
        }
        catch (Exception ex) when (IsImageError(ex) || ex is InvalidOperationException)
        {
            if (_image == original)
            {
                _encoded = null;
                MainImage.Source = original;
                _preview = null;
            }
        }
        finally
        {
            if (_upgrading == original)
                _upgrading = null;
        }
    }


    private Size ViewportPixels()
    {
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(Viewport);
        return new Size(Viewport.ActualWidth * dpi.DpiScaleX, Viewport.ActualHeight * dpi.DpiScaleY);
    }
    private string[] _files = [];
    private int _index;
    private readonly Dictionary<string, CropHistory> _histories = new(StringComparer.OrdinalIgnoreCase);
    private CropHistory _history = new();

    // Store absolute rectangles so browsing a folder doesn't retain decoded images.
    private sealed class CropHistory
    {
        public readonly List<Int32Rect> Steps = [];
        public int Position;
        public Int32Rect Current => Position == 0 ? Int32Rect.Empty : Steps[Position - 1];

        public void Apply(Int32Rect crop)
        {
            crop.X += Current.X;
            crop.Y += Current.Y;
            Steps.RemoveRange(Position, Steps.Count - Position);
            Steps.Add(crop);
            Position++;
        }
    }

    private string _memorySource = "Clipboard";

    private void OpenClipboardImage(BitmapSource image, string source = "Clipboard")
    {
        _preview = null;
        _encoded = null;
        _memorySource = source;
        _files = [];
        _history = new();
        _original = image;
        DisplayCurrent();
    }

    private void OpenFile(string path)
    {
        var image = ImageFormats.Load(path, ViewportPixels());
        string[] files;
        try
        {
            files = Directory.EnumerateFiles(Path.GetDirectoryName(path)!)
                .Where(MediaFormats.Images.Supports)
                .Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            files = [path];
        }

        int index = Array.FindIndex(files, file => string.Equals(file, path, StringComparison.OrdinalIgnoreCase));
        _files = index < 0 ? [path] : files;
        SelectFile(image, Math.Max(0, index));
    }

    private void SelectFile(ImageFormats.LoadedImage loaded, int index)
    {
        var image = loaded.Original;
        _preview = loaded.Preview;
        _encoded = loaded.Encoded;
        _index = index;
        _original = image;
        string path = _files[index];
        if (!_histories.TryGetValue(path, out var history) ||
            history.Steps.Any(r => r.X + r.Width > image.PixelWidth || r.Y + r.Height > image.PixelHeight))
            _histories[path] = history = new CropHistory();

        _history = history;
        DisplayCurrent();
    }

    private void DisplayCurrent()
    {
        if (_original == null)
            return;

        ShowImage(_history.Position == 0 ? _original : new CroppedBitmap(_original, _history.Current), ImageName());
    }

    private string ImageName()
    {
        string name = _files.Length == 0 ? _memorySource : Path.GetFileName(_files[_index]);
        if (_files.Length > 1)
            name = $"{_index + 1} / {_files.Length}   {name}";
        return name;
    }

    private void PreviousImage(object sender, RoutedEventArgs e) => Navigate(-1);
    private void NextImage(object sender, RoutedEventArgs e) => Navigate(1);

    // Keep only the newest destination while one decoder is busy.
    private sealed record NavigationRequest(int Index, int Direction, int Remaining);
    private NavigationRequest? _pendingNavigation;
    private bool _loadingNavigation;

    private void Navigate(int direction)
    {
        if (_files.Length < 2)
            return;

        _download?.Cancel();
        int start = _pendingNavigation?.Index ?? _index;
        int target = (start + direction + _files.Length) % _files.Length;
        _pendingNavigation = target == _index ? null : new NavigationRequest(target, direction, _files.Length - 1);
        if (!_loadingNavigation && _pendingNavigation != null)
            LoadNavigationAsync();
    }

    private async void LoadNavigationAsync()
    {
        _loadingNavigation = true;
        try
        {
            while (_pendingNavigation is { } request)
            {
                string path = _files[request.Index];
                ImageFormats.LoadedImage image;
                Size viewport = ViewportPixels();
                try
                {
                    image = await Task.Run(() => ImageFormats.Load(path, viewport));
                }
                catch (Exception ex) when (IsImageError(ex) || ex is InvalidOperationException)
                {
                    if (!ReferenceEquals(request, _pendingNavigation))
                        continue;

                    if (request.Remaining == 1)
                    {
                        _pendingNavigation = null;
                        MessageBox.Show(this, "No other readable images in this folder.", "ImageViewer");
                        continue;
                    }

                    // Skip deleted or corrupt files without revisiting the displayed image.
                    int next = (request.Index + request.Direction + _files.Length) % _files.Length;
                    if (next == _index)
                        next = (next + request.Direction + _files.Length) % _files.Length;
                    _pendingNavigation = request with { Index = next, Remaining = request.Remaining - 1 };
                    continue;
                }

                if (ReferenceEquals(request, _pendingNavigation))
                    SelectFile(image, request.Index);
            }
        }
        finally
        {
            _loadingNavigation = false;
        }
    }
    private void CanChangeHistory(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = CropOverlay?.Visibility != Visibility.Visible &&
            (e.Command == ApplicationCommands.Undo ? _history.Position > 0 : _history.Position < _history.Steps.Count);
    }

    private void ChangeHistory(object sender, ExecutedRoutedEventArgs e)
    {
        _history.Position += e.Command == ApplicationCommands.Undo ? -1 : 1;
        DisplayCurrent();
    }

    private void CanCopy(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = _image != null;

    private BitmapSource ExportSource() =>
        CropOverlay.Visibility == Visibility.Visible ? new CroppedBitmap(_image!, _crop) : _image!;

    private DataObject CreateCopyData()
    {
        var source = ExportSource();
        var data = new DataObject();
        data.SetImage(source);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        var png = new MemoryStream();
        encoder.Save(png);
        png.Position = 0;
        data.SetData("PNG", png);
        return data;
    }

    private void CopyImage(object sender, ExecutedRoutedEventArgs e)
    {
        try
        {
            Clipboard.SetDataObject(CreateCopyData(), true);
        }
        catch (Exception ex) when (IsImageError(ex))
        {
            MessageBox.Show(this, ex.Message, "Cannot copy image", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
