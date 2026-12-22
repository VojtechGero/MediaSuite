using NAudio.Wave;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AudioPlayer;

public sealed class Waveform : FrameworkElement
{
    Brush Accent => (Brush)FindResource("MediaAccent");
    static readonly Brush Neutral = new SolidColorBrush(Color.FromRgb(95, 98, 106));
    float[] peaks = [];
    readonly DrawingVisual unplayed = new();
    readonly DrawingVisual played = new();
    readonly DrawingVisual marker = new();
    readonly ContainerVisual clipped = new();
    readonly VisualCollection layers;
    readonly RectangleGeometry clip = new();
    bool dirty = true;
    Size barSize;

    public Waveform()
    {
        layers = new VisualCollection(this) { unplayed, clipped, marker };
        clipped.Children.Add(played);
        clipped.Clip = clip;
    }

    protected override int VisualChildrenCount => layers.Count;
    protected override Visual GetVisualChild(int index) => layers[index];
    double progress;

    public event Action<double>? Seek;
    public double Progress
    {
        get => progress;
        set
        {
            if (IsMouseCaptured || progress == value) return;
            double next = Math.Clamp(value, 0, 1);
            bool moved = Math.Round(next * ActualWidth * 2) != Math.Round(progress * ActualWidth * 2);
            progress = next;
            if (moved) InvalidateVisual();
        }
    }

    public void SetPeaks(float[] data)
    {
        peaks = data;
        dirty = true;
        InvalidateVisual();
    }

    public static float[] Analyze(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var reader = new MediaFoundationReader(path);
        if (reader.TotalTime > TimeSpan.FromHours(2)) return [];
        var source = reader.ToSampleProvider();
        double total = reader.TotalTime.TotalSeconds * source.WaveFormat.SampleRate * source.WaveFormat.Channels;
        if (total <= 0) return [];
        float[] result = new float[1600];
        float[] buffer = new float[16384 * source.WaveFormat.Channels];
        long offset = 0;
        int count;
        while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            for (int i = 0; i < count;)
            {
                int bin = Math.Min(result.Length - 1, (int)((offset + i) * result.Length / total));
                long boundary = (long)Math.Ceiling((bin + 1) * total / result.Length);
                int end = (int)Math.Clamp(boundary - offset, i + 1, count);
                float peak = result[bin];
                for (; i < end; i++) peak = Math.Max(peak, Math.Abs(buffer[i]));
                result[bin] = peak;
            }
            offset += count;
            if (offset >= total) break;
        }
        return result;
    }

    StreamGeometry BuildBars()
    {
        var shape = new StreamGeometry();
        using (var ctx = shape.Open())
        {
            int n = Math.Max(1, (int)(ActualWidth / 4));
            for (int i = 0; i < n; i++)
            {
                float peak = 0;
                for (int j = i * peaks.Length / n; j < (i + 1) * peaks.Length / n; j++)
                    peak = Math.Max(peak, peaks[j]);
                double x = i * ActualWidth / n;
                double h = Math.Max(1, Math.Sqrt(Math.Min(1, peak)) * ActualHeight * .47);
                double y = ActualHeight / 2;
                double radius = Math.Min(1.25, h);
                ctx.BeginFigure(new(x, y - h + radius), true, true);
                ctx.BezierTo(new(x, y - h - .25), new(x + 2.5, y - h - .25), new(x + 2.5, y - h + radius), false, true);
                ctx.LineTo(new(x + 2.5, y + h - radius), false, false);
                ctx.BezierTo(new(x + 2.5, y + h + .25), new(x, y + h + .25), new(x, y + h - radius), false, true);
            }
        }
        shape.Freeze();
        return shape;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (dirty || barSize != RenderSize)
        {
            dirty = false;
            barSize = RenderSize;
            var bars = peaks.Length > 0 ? BuildBars() : null;
            PaintLayer(unplayed, Neutral, bars);
            PaintLayer(played, Accent, bars);
        }

        // Clip a cached layer instead of tessellating hundreds of curves on every tick.
        double x = progress * ActualWidth;
        clip.Rect = new Rect(0, 0, x, ActualHeight);
        using var indicator = marker.RenderOpen();
        indicator.DrawRoundedRectangle(Accent, null, new Rect(x - 2, 0, 4, ActualHeight), 2, 2);
    }

    void PaintLayer(DrawingVisual layer, Brush color, Geometry? bars)
    {
        layer.CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX);
        using var dc = layer.RenderOpen();
        if (bars != null) dc.DrawGeometry(color, null, bars);
        else dc.DrawRoundedRectangle(color, null, new Rect(0, ActualHeight / 2 - 1, ActualWidth, 2), 1, 1);
    }

    void PreviewPosition(MouseEventArgs e)
    {
        progress = Math.Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth), 0, 1);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (CaptureMouse()) PreviewPosition(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured) PreviewPosition(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        PreviewPosition(e);
        ReleaseMouseCapture();
        Seek?.Invoke(progress);
    }
}
