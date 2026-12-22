using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace ImageViewer;

public partial class MainWindow
{
    private void ImageMenuOpened(object sender, RoutedEventArgs e)
    {
        bool cropping = CropOverlay.Visibility == Visibility.Visible;
        CropMenu.Visibility = cropping ? Visibility.Collapsed : Visibility.Visible;
        ApplyMenu.Visibility = CancelMenu.Visibility = cropping ? Visibility.Visible : Visibility.Collapsed;
        InfoMenu.IsEnabled = CropMenu.IsEnabled = _image != null;
        SlideMenu.IsEnabled = !cropping && _files.Length > 1;
        SlideMenu.Header = _slides.IsEnabled ? "Stop slideshow" : "Start slideshow";
        SlideMenu.Tag = _slides.IsEnabled ? "\uE71A" : "\uE768";
        RenameMenu.IsEnabled = _files.Length > 0;
    }

    private void ImageMenuClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != SlideMenu)
            EndViewing();
    }

    private void RenameImage(object sender, RoutedEventArgs e)
    {
        if (_files.Length == 0)
            return;

        _pendingNavigation = null;
        string path = _files[_index];
        var dialog = new RenameDialog(path) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.NewPath != path)
            UpdateFilePath(dialog.NewPath);
    }

    private void UpdateFilePath(string newPath)
    {
        _histories.Remove(_files[_index]);
        _histories[newPath] = _history;
        _files[_index] = newPath;
        Array.Sort(_files, StringComparer.CurrentCultureIgnoreCase);
        _index = Array.IndexOf(_files, newPath);
        UpdateFileLabel();
        RefreshInfo();
    }

    private void ToggleInfo(object sender, RoutedEventArgs e)
    {
        InfoPanel.Visibility = InfoPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        RefreshInfo();
    }

    private void RefreshInfo()
    {
        if (InfoPanel.Visibility != Visibility.Visible || _original == null || _image == null)
            return;

        var rows = new Dictionary<string, string>();
        rows["Source"] = _files.Length == 0 ? _memorySource : _files[_index];
        if (_files.Length > 0)
        {
            try
            {
                var file = new FileInfo(_files[_index]);
                rows["File size"] = $"{file.Length:N0} bytes";
                rows["Modified"] = file.LastWriteTime.ToString("g");
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                rows["File"] = "Unavailable";
            }
        }

        rows["Original dimensions"] = $"{_original.PixelWidth} × {_original.PixelHeight} px";
        if (_history.Position > 0)
            rows["Edited dimensions"] = $"{_image.PixelWidth} × {_image.PixelHeight} px";
        rows["Pixel format"] = $"{_original.Format} · {_original.Format.BitsPerPixel} bits per pixel";
        rows["Resolution"] = $"{_original.DpiX:0.##} × {_original.DpiY:0.##} dpi";

        if (_original is BitmapFrame frame)
        {
            // The decoder belongs to the loading thread even when the frame is frozen.
            rows["Format"] = frame.Decoder switch
            {
                JpegBitmapDecoder => "JPEG",
                PngBitmapDecoder => "PNG",
                GifBitmapDecoder => "GIF",
                TiffBitmapDecoder => "TIFF",
                BmpBitmapDecoder => "BMP",
                IconBitmapDecoder => "ICO",
                _ => _files.Length > 0 ? Path.GetExtension(_files[_index])[1..].ToUpperInvariant() : "Bitmap"
            };
            try
            {
                if (frame.Metadata is BitmapMetadata meta)
                {
                    Add("Date taken", () => meta.DateTaken);
                    Add("Camera maker", () => meta.CameraManufacturer);
                    Add("Camera model", () => meta.CameraModel);
                    Add("Title", () => meta.Title);
                    Add("Author", () => meta.Author == null ? null : string.Join(", ", meta.Author));
                    Add("Copyright", () => meta.Copyright);
                    Add("Software", () => meta.ApplicationName);
                }
            }
            catch (Exception ex) when (IsImageError(ex) || ex is InvalidOperationException)
            {
                rows["Metadata"] = "Unavailable";
            }
        }
        InfoRows.ItemsSource = rows;

        void Add(string label, Func<string?> read)
        {
            try
            {
                string? value = read();
                if (!string.IsNullOrWhiteSpace(value))
                    rows[label] = value;
            }
            catch (Exception ex) when (IsImageError(ex) || ex is InvalidOperationException or FormatException)
            {
                // One unsupported metadata field should not hide the rest.
            }
        }
    }
}
