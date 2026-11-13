using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>
/// Alla kända exoplaneter i ett diagram: avstånd till stjärnan mot massa (eller radie), färgade efter
/// upptäcktsmetod. Solsystemets planeter visas som jämförelse. Klicka för att välja.
/// </summary>
public sealed class ExoScatter : FrameworkElement
{
    private const double Left = 64, Bottom = 44, Right = 18, Top = 16;
    private const double XMin = -2.5, XMax = 3.5;   // log10 AU

    private bool _radius;
    /// <summary>Visa radie i stället för massa på y-axeln.</summary>
    public bool ShowRadius { get => _radius; set { _radius = value; InvalidateVisual(); } }

    private Exoplanet? _selected;
    public Exoplanet? Selected { get => _selected; set { _selected = value; InvalidateVisual(); } }

    public event Action<Exoplanet>? PlanetPicked;

    public static readonly (string Method, Color Color)[] Methods =
    [
        ("transit", Color.FromRgb(34, 211, 238)),
        ("RV", Color.FromRgb(251, 146, 60)),
        ("imaging", Color.FromRgb(244, 114, 182)),
        ("microlensing", Color.FromRgb(163, 230, 53)),
        ("timing", Color.FromRgb(250, 204, 21)),
    ];

    private static Color MethodColor(string m)
    {
        foreach (var (mm, c) in Methods) if (mm == m) return c;
        return Color.FromRgb(180, 180, 200);
    }

    public ExoScatter()
    {
        ClipToBounds = true;
        Cursor = Cursors.Cross;
    }

    private double YMin => _radius ? -0.6 : -1.3;
    private double YMax => _radius ? 1.6 : 4.4;

    private double W => Math.Max(1, ActualWidth - Left - Right);
    private double H => Math.Max(1, ActualHeight - Top - Bottom);
    private double X(double au) => Left + (Math.Log10(au) - XMin) / (XMax - XMin) * W;
    private double Y(double v) => Top + (1 - (Math.Log10(v) - YMin) / (YMax - YMin)) * H;

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private readonly Dictionary<uint, SolidColorBrush> _b = [];
    private SolidColorBrush S(Color c)
    {
        uint key = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B);
        if (!_b.TryGetValue(key, out var b)) { b = new SolidColorBrush(c); b.Freeze(); _b[key] = b; }
        return b;
    }
    private Pen Pn(Color c, double w) { var p = new Pen(S(c), w); p.Freeze(); return p; }
    private FormattedText T(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, S(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private readonly List<(Point P, Exoplanet E)> _hits = [];
    private Exoplanet? _hover;
    private Point _hoverPt;

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        if (bounds.Width < 200 || bounds.Height < 150) return;
        dc.DrawRectangle(S(Color.FromRgb(7, 10, 22)), null, bounds);
        var plot = new Rect(Left, Top, W, H);
        var axis = Color.FromRgb(142, 153, 184);
        var grid = Pn(A(Color.FromRgb(60, 80, 130), 0.35), 1);

        for (int e = (int)Math.Ceiling(XMin); e <= XMax; e++)
        {
            double x = X(Math.Pow(10, e));
            dc.DrawLine(grid, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var ft = T(Pow10(e), 11, axis);
            dc.DrawText(ft, new Point(x - ft.Width / 2, plot.Bottom + 6));
        }
        for (int e = (int)Math.Ceiling(YMin); e <= YMax; e++)
        {
            double y = Y(Math.Pow(10, e));
            dc.DrawLine(grid, new Point(plot.Left, y), new Point(plot.Right, y));
            var ft = T(Pow10(e), 11, axis);
            dc.DrawText(ft, new Point(Left - ft.Width - 8, y - ft.Height / 2));
        }
        var xl = T("Avstånd till stjärnan (AU)", 11.5, axis, true);
        dc.DrawText(xl, new Point(plot.Left + plot.Width / 2 - xl.Width / 2, plot.Bottom + 24));
        var yl = T(_radius ? "Radie (jorden = 1)" : "Massa (jorden = 1)", 11.5, axis, true);
        dc.PushTransform(new RotateTransform(-90, 14, plot.Top + plot.Height / 2));
        dc.DrawText(yl, new Point(14 - yl.Width / 2, plot.Top + plot.Height / 2 - yl.Height / 2));
        dc.Pop();

        dc.PushClip(new RectangleGeometry(plot));
        _hits.Clear();
        foreach (var p in ExoplanetCatalog.All)
        {
            double v = _radius ? p.RadiusEarth : p.MassEarth;
            if (double.IsNaN(v) || double.IsNaN(p.A) || v <= 0 || p.A <= 0) continue;
            var pt = new Point(X(p.A), Y(v));
            if (!plot.Contains(pt)) continue;
            dc.DrawEllipse(S(A(MethodColor(p.Method), 0.7)), null, pt, 2.4, 2.4);
            _hits.Add((pt, p));
        }

        // Solsystemets planeter
        var sol = new (string N, double A, double M, double R)[]
        {
            ("Merkurius", 0.387, 0.055, 0.383), ("Venus", 0.723, 0.815, 0.949), ("Jorden", 1, 1, 1), ("Mars", 1.524, 0.107, 0.532),
            ("Jupiter", 5.2, 317.8, 11.21), ("Saturnus", 9.54, 95.2, 9.45), ("Uranus", 19.2, 14.5, 4.01), ("Neptunus", 30.1, 17.1, 3.88),
        };
        foreach (var (n, a, m, r) in sol)
        {
            var pt = new Point(X(a), Y(_radius ? r : m));
            dc.DrawEllipse(S(Colors.White), Pn(Color.FromRgb(255, 225, 120), 2), pt, 5, 5);
            dc.DrawText(T(n, 11.5, Color.FromRgb(255, 230, 160), true), new Point(pt.X + 8, pt.Y - 8));
        }

        if (_selected is { } sp)
        {
            double v = _radius ? sp.RadiusEarth : sp.MassEarth;
            if (!double.IsNaN(v) && !double.IsNaN(sp.A))
            {
                var pt = new Point(X(sp.A), Y(v));
                dc.DrawEllipse(null, Pn(Colors.White, 2), pt, 8, 8);
                dc.DrawText(T(sp.Name, 12.5, Colors.White, true), new Point(pt.X + 11, pt.Y - 9));
            }
        }

        if (_hover is { } hp)
        {
            var ft = T($"{hp.Name} · {hp.MethodSwedish} {hp.Year}", 12, Color.FromRgb(232, 236, 248), true);
            var rect = new Rect(_hoverPt.X + 14, _hoverPt.Y + 10, ft.Width + 14, ft.Height + 6);
            if (rect.Right > plot.Right) rect.X = _hoverPt.X - rect.Width - 10;
            dc.DrawRoundedRectangle(S(A(Color.FromRgb(20, 27, 49), 0.94)), Pn(Color.FromRgb(38, 48, 79), 1), rect, 6, 6);
            dc.DrawText(ft, new Point(rect.X + 7, rect.Y + 3));
        }
        dc.Pop();
        dc.DrawRectangle(null, Pn(Color.FromRgb(38, 48, 79), 1), plot);

        // Teckenförklaring
        double lx = plot.Left + 10, ly = plot.Top + 8;
        foreach (var (m, c) in Methods)
        {
            int count = ExoplanetCatalog.All.Count(p => p.Method == m);
            dc.DrawEllipse(S(c), null, new Point(lx + 5, ly + 8), 4, 4);
            var ft = T($"{Exoplanet.MethodName(m)} ({count})", 11.5, Color.FromRgb(210, 218, 240));
            dc.DrawText(ft, new Point(lx + 14, ly));
            ly += 18;
        }
    }

    private static string Pow10(int e) => e switch
    {
        <= -3 => "0,001",
        -2 => "0,01",
        -1 => "0,1",
        0 => "1",
        1 => "10",
        2 => "100",
        3 => "1 000",
        _ => "10 000",
    };

    private Exoplanet? Nearest(Point pos)
    {
        Exoplanet? best = null;
        double bd = 8;
        foreach (var (p, e) in _hits)
        {
            double d = (p - pos).Length;
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hoverPt = e.GetPosition(this);
        var h = Nearest(_hoverPt);
        bool changed = !ReferenceEquals(h, _hover);
        _hover = h;
        Cursor = h is null ? Cursors.Cross : Cursors.Hand;
        if (changed || h is not null) InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover is not null) { _hover = null; InvalidateVisual(); }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (Nearest(e.GetPosition(this)) is { } p)
        {
            Selected = p;
            PlanetPicked?.Invoke(p);
        }
    }
}
