using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ImageViewer;

public partial class MainWindow
{
    private enum EditKind { Crop, Left, Right, Horizontal, Vertical, Resize }

    // Each operation uses the pixel coordinates of the previous result.
    private sealed record Edit(EditKind Kind, Int32Rect Area = default)
    {
        public BitmapSource Render(BitmapSource source) => Kind switch
        {
            EditKind.Crop => new CroppedBitmap(source, Area),
            EditKind.Left => new TransformedBitmap(source, new RotateTransform(-90)),
            EditKind.Right => new TransformedBitmap(source, new RotateTransform(90)),
            EditKind.Horizontal => new TransformedBitmap(source, new ScaleTransform(-1, 1)),
            EditKind.Vertical => new TransformedBitmap(source, new ScaleTransform(1, -1)),
            EditKind.Resize => new TransformedBitmap(source, new ScaleTransform(
                (double)Area.Width / source.PixelWidth, (double)Area.Height / source.PixelHeight)),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private sealed class EditHistory(BitmapSource? source = null)
    {
        private readonly int _width = source?.PixelWidth ?? 0;
        private readonly int _height = source?.PixelHeight ?? 0;
        public readonly List<Edit> Steps = [];
        public int Position;
        public bool Matches(BitmapSource image) => image.PixelWidth == _width && image.PixelHeight == _height;

        public BitmapSource Render(BitmapSource image)
        {
            for (int i = 0; i < Position; i++)
                image = Steps[i].Render(image);
            return image;
        }
    }

    private void ApplyEdit(Edit edit)
    {
        if (_image == null)
            return;

        var result = edit.Render(_image);
        _history.Steps.RemoveRange(_history.Position, _history.Steps.Count - _history.Position);
        _history.Steps.Add(edit);
        _history.Position++;
        ShowImage(result, ImageName());
    }

    private void OpenTools(object sender, RoutedEventArgs e)
    {
        Tools.ContextMenu!.PlacementTarget = Tools;
        Tools.ContextMenu.Placement = PlacementMode.Bottom;
        Tools.ContextMenu.IsOpen = true;
    }

    private void TransformImage(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { CommandParameter: string kind })
            ApplyEdit(new Edit(Enum.Parse<EditKind>(kind)));
    }

    private void ResizeImage(object sender, RoutedEventArgs e)
    {
        if (_image == null)
            return;
        _pendingNavigation = null;
        StopPicking();
        var dialog = new ResizeDialog(_image.PixelWidth, _image.PixelHeight) { Owner = this, Icon = Icon };
        if (dialog.ShowDialog() == true && (dialog.Result.Width != _image.PixelWidth || dialog.Result.Height != _image.PixelHeight))
            ApplyEdit(new Edit(EditKind.Resize, dialog.Result));
    }

    private BitmapSource? _picker;

    private void TogglePicker(object sender, RoutedEventArgs e)
    {
        if (_picker != null)
        {
            StopPicking();
            return;
        }
        if (_image == null || CropOverlay.Visibility == Visibility.Visible)
            return;

        _pendingNavigation = null;
        // A lazy PNG can otherwise be decoded again on every pointer movement.
        // Keep this pixel buffer only while the picker is active.
        BitmapSource pixels = _encoded != null && _image == _original ? new WriteableBitmap(_image) : _image;
        _picker = new FormatConvertedBitmap(pixels, PixelFormats.Bgra32, null, 0);
        Navigation.Visibility = Visibility.Collapsed;
        Viewport.Cursor = Cursors.Cross;
        ColorPanel.Visibility = Visibility.Visible;
        ColorText.Text = "Point at a pixel · Click to copy HEX · Esc to exit";
        Swatch.Background = Brushes.Transparent;
    }

    private void StopPicking()
    {
        if (_picker == null)
            return;
        _picker = null;
        ColorPanel.Visibility = Visibility.Collapsed;
        Navigation.Visibility = _files.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        Viewport.Cursor = CanPan ? Cursors.Hand : Cursors.Arrow;
    }

    private void PickPixel(Point point, bool copy)
    {
        if (_picker == null)
            return;
        int x = (int)Math.Floor((point.X - _offset.X) * 100 / _zoom);
        int y = (int)Math.Floor((point.Y - _offset.Y) * 100 / _zoom);
        if (x < 0 || y < 0 || x >= _picker.PixelWidth || y >= _picker.PixelHeight)
            return;
        ColorPanel.VerticalAlignment = point.Y > Viewport.ActualHeight - 108
            ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        byte[] pixel = new byte[4];
        _picker.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        var color = Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
        string hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        Swatch.Background = new SolidColorBrush(color);
        ColorText.Text = $"{hex}    RGB {color.R}, {color.G}, {color.B}    A {color.A}";
        if (!copy)
            return;

        try
        {
            Clipboard.SetText(hex);
            ColorText.Text += "    Copied";
        }
        catch (ExternalException) { ColorText.Text += "    Clipboard busy"; }
    }
}
