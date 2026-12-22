using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AudioPlayer;

public partial class Sleeve : UserControl
{
    public ImageSource? Image
    {
        set
        {
            Art.ImageSource = value;
            Backing.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    public Sleeve()
    {
        InitializeComponent();
        var rings = new GeometryGroup();
        for (int r = 66; r <= 134; r += 2)
        {
            if (r is 82 or 104 or 120) continue;
            rings.Children.Add(new EllipseGeometry(new Point(144, 144), r, r));
        }
        rings.Freeze();
        Grooves.Data = rings;

        // A series of offset curves printed as a single vector, independent of the live waveform.
        var lines = new StreamGeometry();
        using (var ctx = lines.Open())
        {
            for (int line = 0; line < 26; line++)
            {
                double t = line / 25d;
                double y = 124 + 100 * t;
                ctx.BeginFigure(new Point(0, y - 28), false, false);
                ctx.BezierTo(new Point(84, y - 102 + t * 88), new Point(72, y + 100 - t * 48),
                    new Point(156, y - 22), true, true);
                ctx.BezierTo(new Point(226, y - 150 + t * 156), new Point(224, y + 46),
                    new Point(300, y - 28), true, true);
            }
        }
        lines.Freeze();
        Contours.Data = lines;
    }
}
