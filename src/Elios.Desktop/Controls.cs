using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Elios.App;

/// <summary>Dekoratives Siegel: Kreise, Zeichen und ein Hexagramm. Drehen geschieht per Animation (Klasse "spin").</summary>
public sealed class SigilRing : Control
{
    public static readonly StyledProperty<IBrush> StrokeProperty = AvaloniaProperty.Register<SigilRing, IBrush>(nameof(Stroke), new SolidColorBrush(Color.FromRgb(0xEC, 0xE9, 0xE2)));
    public IBrush Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    static SigilRing() => AffectsRender<SigilRing>(StrokeProperty);

    public SigilRing() { RenderTransform = new RotateTransform(); }

    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width, h = Bounds.Height, r = Math.Min(w, h) / 2 - 1;
        if (r <= 4) return;
        var c = new Point(w / 2, h / 2);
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
                    if (k == 0) ctx.BeginFigure(p, false); else ctx.LineTo(p);
                }
                ctx.EndFigure(true);
            }
            dc.DrawGeometry(null, thin, g);
        }
        for (int k = 0; k < 6; k++)
            dc.DrawEllipse(null, thin, P(c, -Math.PI / 2 + k * Math.PI / 3, r * 0.62), r * 0.05, r * 0.05);
    }

    static Point P(Point c, double a, double d) => new(c.X + Math.Cos(a) * d, c.Y + Math.Sin(a) * d);
}

/// <summary>Runder Fortschritt wie ein Siegel: heller Bogen, Zahl in der Mitte.</summary>
public sealed class ProgressSeal : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<ProgressSeal, double>(nameof(Value));
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    static ProgressSeal() => AffectsRender<ProgressSeal>(ValueProperty);

    static readonly IBrush Track = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x24));
    static readonly IBrush Tick = new SolidColorBrush(Color.FromArgb(0x80, 0xEC, 0xE9, 0xE2));
    static readonly IBrush Bone = new SolidColorBrush(Color.FromRgb(0xEC, 0xE9, 0xE2));

    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width, h = Bounds.Height, size = Math.Min(w, h);
        if (size < 20) return;
        var c = new Point(w / 2, h / 2);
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
            var pen = new Pen(Bone, 3) { LineCap = PenLineCap.Flat };
            double end = -Math.PI / 2 + v / 100 * 2 * Math.PI;
            var endPt = new Point(c.X + Math.Cos(end) * ring, c.Y + Math.Sin(end) * ring);
            if (v >= 99.9) dc.DrawEllipse(null, pen, c, ring, ring);
            else
            {
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(c.X, c.Y - ring), false);
                    ctx.ArcTo(endPt, new Size(ring, ring), 0, v > 50, SweepDirection.Clockwise);
                    ctx.EndFigure(false);
                }
                dc.DrawGeometry(null, pen, g);
            }
            dc.DrawEllipse(Bone, null, endPt, 4, 4);
        }
        var text = new FormattedText($"{(int)v}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Book Antiqua, Palatino, Georgia")), size * 0.24, Bone);
        var pct = new FormattedText("P R O Z E N T", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Courier New, Courier")), size * 0.06, Tick);
        dc.DrawText(text, new Point(c.X - text.Width / 2, c.Y - text.Height / 2 - size * 0.04));
        dc.DrawText(pct, new Point(c.X - pct.Width / 2, c.Y + text.Height / 2 - size * 0.06));
    }
}

/// <summary>Bild aus einer Adresse (https oder Datei), im Hintergrund geladen und zwischengespeichert.</summary>
public sealed class WebImage : Image
{
    public static readonly StyledProperty<string?> UrlProperty = AvaloniaProperty.Register<WebImage, string?>(nameof(Url));
    public static readonly StyledProperty<int> DecodeWidthProperty = AvaloniaProperty.Register<WebImage, int>(nameof(DecodeWidth));
    public string? Url { get => GetValue(UrlProperty); set => SetValue(UrlProperty, value); }
    public int DecodeWidth { get => GetValue(DecodeWidthProperty); set => SetValue(DecodeWidthProperty, value); }

    protected override Type StyleKeyOverride => typeof(Image);

    protected override async void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != UrlProperty && e.Property != DecodeWidthProperty) return;
        var url = Url;
        Source = null;
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
        var bmp = await Ui.LoadImageAsync(uri, DecodeWidth);
        if (Url == url) Source = bmp;
    }
}
