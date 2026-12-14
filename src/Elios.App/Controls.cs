using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Elios.App;

/// <summary>Dekoratives Siegel: Kreise, Zeichen und ein Hexagramm. Drehen geschieht per Animation im XAML.</summary>
public sealed class SigilRing : FrameworkElement
{
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(SigilRing),
        new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0xEC, 0xE9, 0xE2)), FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) / 2 - 1;
        if (r <= 4) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        var thin = new Pen(Stroke, Math.Max(0.6, r / 160));
        var thick = new Pen(Stroke, Math.Max(1, r / 90));
        dc.DrawEllipse(null, thick, c, r, r);
        dc.DrawEllipse(null, thin, c, r * 0.93, r * 0.93);
        dc.DrawEllipse(null, thin, c, r * 0.62, r * 0.62);
        dc.DrawEllipse(null, thin, c, r * 0.22, r * 0.22);
        for (int i = 0; i < 72; i++)
        {
            double a = i * Math.PI / 36, inner = i % 6 == 0 ? 0.80 : 0.88;
            dc.DrawLine(thin, P(c, a, r * inner), P(c, a, r * 0.93));
        }
        for (int t = 0; t < 2; t++)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                for (int k = 0; k < 3; k++)
                {
                    var p = P(c, -Math.PI / 2 + t * Math.PI / 3 + k * 2 * Math.PI / 3, r * 0.62);
                    if (k == 0) ctx.BeginFigure(p, false, true); else ctx.LineTo(p, true, true);
                }
            }
            dc.DrawGeometry(null, thin, g);
        }
        for (int k = 0; k < 6; k++)
            dc.DrawEllipse(null, thin, P(c, -Math.PI / 2 + k * Math.PI / 3, r * 0.62), r * 0.05, r * 0.05);
    }

    static Point P(Point c, double a, double d) => new(c.X + Math.Cos(a) * d, c.Y + Math.Sin(a) * d);
}

/// <summary>Runder Fortschritt wie ein Siegel: goldener Bogen, Zahl in der Mitte.</summary>
public sealed class ProgressSeal : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(ProgressSeal),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    static readonly Brush Track = Frozen(new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x24)));
    static readonly Brush Tick = Frozen(new SolidColorBrush(Color.FromArgb(0x80, 0xEC, 0xE9, 0xE2)));
    static readonly Brush Bone = Frozen(new SolidColorBrush(Color.FromRgb(0xEC, 0xE9, 0xE2)));
    static readonly Brush Arc = Bone;
    static readonly Brush Glow = Bone;

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size < 20) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        double r = size / 2 - 10, v = Math.Clamp(Value, 0, 100);
        var tickPen = new Pen(Tick, 1);
        for (int i = 0; i < 60; i++)
        {
            double a = i * Math.PI / 30, len = i % 5 == 0 ? 7 : 3;
            dc.DrawLine(tickPen, new Point(c.X + Math.Cos(a) * (r + 3), c.Y + Math.Sin(a) * (r + 3)), new Point(c.X + Math.Cos(a) * (r + 3 + len), c.Y + Math.Sin(a) * (r + 3 + len)));
        }
        double ring = r - 8;
        dc.DrawEllipse(null, new Pen(Track, 3), c, ring, ring);
        dc.DrawEllipse(null, new Pen(Track, 1), c, ring - 9, ring - 9);
        if (v > 0)
        {
            var pen = new Pen(Arc, 3) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
            double end = -Math.PI / 2 + v / 100 * 2 * Math.PI;
            var endPt = new Point(c.X + Math.Cos(end) * ring, c.Y + Math.Sin(end) * ring);
            if (v >= 99.9) dc.DrawEllipse(null, pen, c, ring, ring);
            else
            {
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(c.X, c.Y - ring), false, false);
                    ctx.ArcTo(endPt, new Size(ring, ring), 0, v > 50, SweepDirection.Clockwise, true, true);
                }
                dc.DrawGeometry(null, pen, g);
            }
            dc.DrawEllipse(Glow, null, endPt, 4, 4);
        }
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var text = new FormattedText($"{(int)v}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Book Antiqua, Georgia"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size * 0.24, Bone, dpi);
        var pct = new FormattedText("P R O Z E N T", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Courier New"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size * 0.06, Tick, dpi);
        dc.DrawText(text, new Point(c.X - text.Width / 2, c.Y - text.Height / 2 - size * 0.04));
        dc.DrawText(pct, new Point(c.X - pct.Width / 2, c.Y + text.Height / 2 - size * 0.06));
    }

    static Brush Frozen(Brush b) { b.Freeze(); return b; }
}
