using System.Windows;

namespace ImageViewer;

public partial class ResizeDialog : Window
{
    private readonly double _ratio;
    private bool _sync;
    public Int32Rect Result { get; private set; }

    public ResizeDialog(int width, int height)
    {
        InitializeComponent();
        WindowTheme.Apply(this);
        _ratio = (double)width / height;
        Original.Text = $"Original   {width} × {height} px";
        PixelsX.Text = width.ToString();
        PixelsX.SelectAll();
        PixelsX.Focus();
    }

    private void SyncSize(object sender, RoutedEventArgs e)
    {
        if (_sync || KeepRatio?.IsChecked != true || _ratio <= 0)
            return;
        bool fromHeight = sender == PixelsY;
        if (!int.TryParse((fromHeight ? PixelsY : PixelsX).Text, out int value) || value <= 0)
            return;
        _sync = true;
        (fromHeight ? PixelsX : PixelsY).Text = Math.Max(1, Math.Round(fromHeight ? value * _ratio : value / _ratio)).ToString();
        _sync = false;
    }

    private void Confirm(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(PixelsX.Text, out int width) || !int.TryParse(PixelsY.Text, out int height) ||
            width is < 1 or > 32768 || height is < 1 or > 32768 || (long)width * height > 100_000_000)
        {
            Error.Text = "Use 1–32,768 pixels per side and at most 100 megapixels.";
            return;
        }
        Result = new Int32Rect(0, 0, width, height);
        DialogResult = true;
    }
}
