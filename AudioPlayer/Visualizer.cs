using System.Windows;
using System.Windows.Media;
using static System.Math;

namespace AudioPlayer;

public enum VisualMode { Orbit, Ribbons, Spectrum }

public sealed class Visualizer : FrameworkElement
{
    Point[] points = [];
    readonly float[] target = new float[TrackSpectrum.Bands];
    readonly double[] bands = new double[TrackSpectrum.Bands];
    readonly double[] peaks = new double[TrackSpectrum.Bands];
    readonly Pen[] ink = new Pen[32];
    readonly Brush[] leds = new Brush[32];
    readonly Brush night = new SolidColorBrush(Color.FromRgb(7, 8, 17));
    readonly RadialGradientBrush nebula = new(Color.FromRgb(37, 19, 62), Color.FromRgb(7, 8, 17));
    double time, bass, mid, treble;
    public VisualMode Mode { get; set; }

    public Visualizer()
    {
        ClipToBounds = true;
        for (int i = 0; i < ink.Length; i++)
        {
            double t = i / 31d;
            var color = Color.FromRgb(
                (byte)(56 + 199 * Min(1, t * 1.65)),
                (byte)(81 + 148 * Pow(Abs(2 * t - 1), 2)),
                (byte)(255 - 164 * Max(0, t * 2 - 1)));
            leds[i] = new SolidColorBrush(color);
            leds[i].Freeze();
            color.A = (byte)(65 + 165 * Pow(Abs(Sin(t * PI * 2)), 5));
            ink[i] = new Pen(new SolidColorBrush(color), i % 8 == 0 ? 1.8 : 1.05);
            ink[i].Freeze();
        }
    }

    internal void Update(TrackSpectrum spectrum, double position)
    {
        spectrum.Sample(position, target);
        time = position;
        bass = mid = treble = 0;
        for (int i = 0; i < bands.Length; i++)
        {
            bands[i] += (target[i] - bands[i]) * (target[i] >= bands[i] ? .65 : .16);
            peaks[i] = Max(bands[i], peaks[i] - .015);
            if (i < 15) bass = Max(bass, bands[i]);
            else if (i < 32) mid = Max(mid, bands[i]);
            else treble = Max(treble, bands[i]);
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 1 || h < 1) return;
        dc.DrawRectangle(Mode == VisualMode.Spectrum ? night : nebula, null, new Rect(RenderSize));
        if (Mode == VisualMode.Spectrum)
        {
            DrawSpectrum(dc, w, h);
            return;
        }

        // Separate parametric traces deform with low, middle and high frequency energy.
        double size = Min(w, h);
        double beat = time * .85;
        int segments = Math.Clamp((int)(size * .32), 128, 256);
        if (points.Length != segments) points = new Point[segments];
        for (int line = 0; line < ink.Length; line++)
        {
            double t = line / 31d;
            double phase = t * PI * 2;
            var path = new StreamGeometry();
            using (var ctx = path.Open())
            {
                for (int i = 0; i <= segments; i++)
                {
                    double u = (double)i / segments, angle = 2 * PI * u;
                    double level = bands[(int)(Abs(2 * u - 1) * (bands.Length - 1))];
                    double x, y;
                    if (Mode == VisualMode.Orbit)
                    {
                        double warp = .13 * Sin(phase + beat) + .08 * Sin(3 * angle - beat);
                        double r = .268 + .07 * bass + .044 * Sin(phase + 2 * angle + beat)
                            + (.046 + .025 * mid) * Sin(3 * angle - 1.6 * beat + 1.8 * Cos(phase))
                            + (.014 + .027 * treble) * Cos(7 * angle + beat + phase)
                            + .028 * level * Sin(16 * angle + phase);
                        double a = angle + .31 * beat + warp;
                        x = w / 2 + size * (r * Cos(a) + .072 * Cos(2 * angle + phase + beat));
                        y = h / 2 + size * .87 * (r * Sin(a) + .043 * Sin(2 * angle + phase));
                    }
                    else
                    {
                        x = u * w;
                        y = h * (.5 + (.12 + bass * .1) * Sin(angle * 1.5 + phase * .42 + beat)
                            + (.05 + mid * .13) * Cos(angle * 2 - beat * .8 + phase)
                            + (.035 + treble * .045) * Sin(5 * angle + 2 * beat - t * 2)
                            + .045 * level * Sin(14 * angle + phase));
                    }
                    if (i == 0) ctx.BeginFigure(new Point(x, y), false, Mode == VisualMode.Orbit);
                    else points[i - 1] = new Point(x, y);
                }
                ctx.PolyLineTo(points, true, false);
            }
            path.Freeze();
            dc.DrawGeometry(null, ink[line], path);
        }
    }

    void DrawSpectrum(DrawingContext dc, double w, double h)
    {
        double pitch = w * .88 / bands.Length, step = h * .76 / 32;
        for (int i = 0; i < bands.Length; i++)
        {
            double x = w * .06 + pitch * i;
            for (int j = 0; j < 32; j++)
            {
                var cell = new Rect(x, h * .88 - (j + 1) * step, pitch * .8, step * .78);
                if (j <= bands[i] * 31) dc.DrawRectangle(leds[j], null, cell);
                else if (j == (int)(peaks[i] * 31)) dc.DrawRectangle(Brushes.White, null, cell);
            }
        }
    }
}
