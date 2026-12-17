using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ImageViewer;

public partial class MainWindow
{
    private void SaveImage(object sender, ExecutedRoutedEventArgs e)
    {
        if (_image == null)
            return;

        _pendingNavigation = null;
        string? path = _files.Length > 0 ? _files[_index] : null;
        var dialog = new SaveFileDialog
        {
            Title = CropOverlay.Visibility == Visibility.Visible ? "Save selection as" : "Save image as",
            InitialDirectory = Path.GetDirectoryName(path) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            FileName = path == null ? "Image" : Path.GetFileNameWithoutExtension(path) + " - edited",
            Filter = "PNG (*.png)|*.png|JPEG (*.jpg, *.jpeg)|*.jpg;*.jpeg|WebP|*.webp|BMP|*.bmp|TIFF|*.tif;*.tiff|GIF|*.gif",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            string target = dialog.FileName;
            SaveToFile(ExportSource(), target);
            _histories.Remove(target);
            if (string.Equals(target, path, StringComparison.OrdinalIgnoreCase))
            {
                // Stored crop coordinates refer to the old file.
                OpenFile(target);
            }
            else if (path != null && !_files.Contains(target, StringComparer.OrdinalIgnoreCase) &&
                     string.Equals(Path.GetDirectoryName(target), Path.GetDirectoryName(path), StringComparison.OrdinalIgnoreCase))
            {
                _files = _files.Append(target).Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
                _index = Array.IndexOf(_files, path);
                FileName.Text = ImageName();
                if (CropOverlay.Visibility != Visibility.Visible)
                    Navigation.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex) when (IsImageError(ex) || ex is InvalidOperationException)
        {
            MessageBox.Show(this, ex.Message, "Cannot save image", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static void SaveToFile(BitmapSource source, string path)
    {
        BitmapEncoder? encoder = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => new PngBitmapEncoder(),
            ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = 95 },
            ".webp" => null, // WebP uses SkiaSharp instead of a WPF encoder.
            ".bmp" => new BmpBitmapEncoder(),
            ".tif" or ".tiff" => new TiffBitmapEncoder(),
            ".gif" => new GifBitmapEncoder(),
            _ => throw new NotSupportedException("Choose PNG, JPEG, WebP, BMP, TIFF or GIF.")
        };

        if (encoder is JpegBitmapEncoder && (source.Format == PixelFormats.Bgra32 ||
            source.Format == PixelFormats.Pbgra32 || source.Palette?.Colors.Any(c => c.A < 255) == true))
        {
            // JPEG has no alpha channel. Composite transparent pixels over white.
            var visual = new DrawingVisual();
            var bounds = new Rect(0, 0, source.PixelWidth, source.PixelHeight);
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(Brushes.White, null, bounds);
                context.DrawImage(source, bounds);
            }
            var flattened = new RenderTargetBitmap(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            flattened.Render(visual);
            source = flattened;
        }

        encoder?.Frames.Add(BitmapFrame.Create(source));
        // Replace an existing file only after the entire image has been encoded.
        string temp = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (output)
            {
                if (encoder == null)
                    ImageFormats.SaveWebP(source, output);
                else
                    encoder.Save(output);
            }
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }
}
