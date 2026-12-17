using NAudio.Wave;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AudioPlayer;

public sealed class Waveform : FrameworkElement
{
    static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(255, 161, 106));
    static readonly Brush Neutral = new SolidColorBrush(Color.FromRgb(94, 97, 112));
    float[] peaks = [];
    StreamGeometry? bars;
    double progress;

    public event Action<double>? Seek;
    public double Progress
    {
        get => progress;
        set
        {
            if (IsMouseCaptured || progress == value) return;
            progress = Math.Clamp(value, 0, 1);
            InvalidateVisual();
        }
    }

    public void SetPeaks(float[] data)
    {
        peaks = data;
        bars = null;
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

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        bars = null;
        base.OnRenderSizeChanged(info);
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
                ctx.BeginFigure(new(x, y - h), true, true);
                ctx.LineTo(new(x + 2.5, y - h), false, false);
                ctx.LineTo(new(x + 2.5, y + h), false, false);
                ctx.LineTo(new(x, y + h), false, false);
            }
        }
        shape.Freeze();
        return shape;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        bars ??= BuildBars();
        dc.DrawGeometry(Neutral, null, bars);
        double x = progress * ActualWidth;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, x, ActualHeight)));
        dc.DrawGeometry(Accent, null, bars);
        dc.Pop();
        dc.DrawRoundedRectangle(Accent, null, new Rect(x - 1, 0, 2, ActualHeight), 1, 1);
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
