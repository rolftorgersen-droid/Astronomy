using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Astronomy.Controls;

/// <summary>Ett grundämnes spektrallinjer (nm, i luft) och en kort förklaring.</summary>
public sealed record Element(string Name, (double Nm, string Label)[] Lines, string About);

/// <summary>
/// Spektrallinjer och rödförskjutning: varje grundämne har sitt eget "streckkodsmönster" av linjer.
/// Överst spektret i laboratoriet, under det samma linjer förskjutna med z. För väte ritas också energinivåerna
/// som linjerna kommer från (Bohrs modell).
/// </summary>
public sealed class SpectrumCanvas : FrameworkElement
{
    public static readonly Element[] Elements =
    [
        new("Väte (H)", [(410.17, "Hδ"), (434.05, "Hγ"), (486.13, "Hβ"), (656.28, "Hα")],
            "Universums vanligaste grundämne. Linjerna i synligt ljus kallas Balmerserien – elektronen hoppar ned till nivå 2."),
        new("Helium (He)", [(447.15, ""), (471.31, ""), (492.19, ""), (501.57, ""), (587.56, "D3"), (667.82, "")],
            "Upptäcktes 1868 i solens spektrum innan det hittades på jorden – därav namnet efter Helios, solguden."),
        new("Natrium (Na)", [(588.995, "D2"), (589.592, "D1")],
            "Två linjer mycket nära varandra i gult – samma gula sken som i gamla gatlyktor."),
        new("Kalcium (Ca)", [(393.37, "K"), (396.85, "H"), (422.67, "")],
            "Kalciumlinjerna H och K är bland de starkaste i solens och galaxers spektrum."),
        new("Syre, joniserat (O III)", [(495.89, ""), (500.68, "")],
            "Lyser grönt i planetariska nebulosor. Linjerna var länge ett mysterium och tillskrevs ett okänt ämne, \"nebulium\"."),
        new("Järn (Fe)", [(404.58, ""), (427.18, ""), (438.35, ""), (495.76, ""), (516.75, ""), (527.04, "")],
            "Järn ger tusentals linjer i solens spektrum – här är några av de tydligaste."),
    ];

    private int _element;
    private bool _emission;
    private double _z;

    public int ElementIndex { get => _element; set { _element = Math.Clamp(value, 0, Elements.Length - 1); InvalidateVisual(); } }
    /// <summary>Emission (lysande gas) i stället för absorption (stjärnljus genom gas).</summary>
    public bool Emission { get => _emission; set { _emission = value; InvalidateVisual(); } }
    /// <summary>Rödförskjutning z = Δλ/λ.</summary>
    public double Z { get => _z; set { _z = value; InvalidateVisual(); } }

    public SpectrumCanvas() => ClipToBounds = true;

    private const double LMin = 380, LMax = 750;

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    private static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen Pn(Color c, double w, bool dash = false)
    {
        var p = new Pen(S(c), w);
        if (dash) p.DashStyle = new DashStyle([3, 3], 0);
        p.Freeze();
        return p;
    }
    private FormattedText T(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, S(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(4, 6, 14)), null, bounds);
        if (bounds.Width < 200 || bounds.Height < 200) return;
        var sv = CultureInfo.GetCultureInfo("sv-SE");
        var axis = Color.FromRgb(142, 153, 184);
        var el = Elements[_element];

        double left = 40, width = bounds.Width - 80;
        double X(double nm) => left + (nm - LMin) / (LMax - LMin) * width;

        var lab = new Rect(left, 40, width, 54);
        var obs = new Rect(left, 150, width, 54);

        DrawStrip(dc, lab, el, 0);
        DrawStrip(dc, obs, el, _z);
        dc.DrawText(T("I laboratoriet (källan står still)", 12, Color.FromRgb(232, 236, 248), true), new Point(left, lab.Top - 22));
        string zText = Math.Abs(_z) < 1e-6 ? "Observerat – ingen förskjutning"
            : _z > 0 ? $"Observerat – rödförskjutet, z = {_z.ToString("0.0000", sv)}" : $"Observerat – blåförskjutet, z = {_z.ToString("0.0000", sv)}";
        dc.DrawText(T(zText, 12, _z > 0 ? Color.FromRgb(255, 140, 120) : _z < 0 ? Color.FromRgb(140, 170, 255) : Color.FromRgb(232, 236, 248), true),
            new Point(left, obs.Top - 22));

        // Linjer mellan laboratoriet och observationen
        foreach (var (nm, label) in el.Lines)
        {
            double shifted = nm * (1 + _z);
            var a = new Point(X(nm), lab.Bottom);
            var b = new Point(Math.Clamp(X(shifted), left - 10, left + width + 10), obs.Top);
            dc.DrawLine(Pn(A(Colors.White, 0.35), 1, dash: true), a, b);
            if (label.Length > 0)
            {
                var ft = T(label, 10.5, axis);
                dc.DrawText(ft, new Point(a.X - ft.Width / 2, lab.Bottom + 2));
            }
        }
        int outside = el.Lines.Count(l => l.Nm * (1 + _z) > LMax);
        if (outside > 0)
        {
            var ft = T($"{outside} {(outside == 1 ? "linje har" : "linjer har")} flyttats ut i infrarött →", 11, Color.FromRgb(255, 140, 120));
            dc.DrawText(ft, new Point(left + width - ft.Width, obs.Bottom + 4));
        }

        // Våglängdsskala
        for (int nm = 400; nm <= 750; nm += 50)
        {
            double x = X(nm);
            var ft = T($"{nm} nm", 10, axis);
            dc.DrawText(ft, new Point(x - ft.Width / 2, obs.Bottom + 22));
        }

        // Bohrs modell för väte
        if (_element == 0)
            DrawBohr(dc, new Rect(left, obs.Bottom + 52, width, bounds.Height - obs.Bottom - 62));
        else
        {
            var about = T(el.About, 13, A(Colors.White, 0.8));
            about.MaxTextWidth = width;
            dc.DrawText(about, new Point(left, obs.Bottom + 56));
        }
    }

    private void DrawStrip(DrawingContext dc, Rect r, Element el, double z)
    {
        double X(double nm) => r.Left + (nm - LMin) / (LMax - LMin) * r.Width;
        if (_emission)
            dc.DrawRectangle(S(Color.FromRgb(6, 6, 10)), Pn(Color.FromRgb(38, 48, 79), 1), r);
        else
        {
            var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i <= 20; i++)
            {
                double nm = LMin + (LMax - LMin) * i / 20;
                rainbow.GradientStops.Add(new GradientStop(BlackbodyCanvas.Wavelength(nm), i / 20.0));
            }
            rainbow.Freeze();
            dc.DrawRectangle(rainbow, null, r);
        }
        dc.PushClip(new RectangleGeometry(r));
        foreach (var (nm, _) in el.Lines)
        {
            double l = nm * (1 + z);
            double x = X(l);
            if (_emission)
            {
                var c = BlackbodyCanvas.Wavelength(l);
                var glow = new LinearGradientBrush(A(c, 0), A(c, 0), 0);
                glow.GradientStops.Clear();
                glow.GradientStops.Add(new GradientStop(A(c, 0), 0));
                glow.GradientStops.Add(new GradientStop(A(c, 1), 0.5));
                glow.GradientStops.Add(new GradientStop(A(c, 0), 1));
                glow.Freeze();
                dc.DrawRectangle(glow, null, new Rect(x - 5, r.Top, 10, r.Height));
                dc.DrawRectangle(S(c), null, new Rect(x - 1, r.Top, 2, r.Height));
            }
            else
                dc.DrawRectangle(S(Color.FromRgb(8, 8, 12)), null, new Rect(x - 1.5, r.Top, 3, r.Height));
        }
        dc.Pop();
    }

    /// <summary>Energinivåerna i väteatomen, Eₙ = −13,6 eV / n², med Balmerövergångarna ned till n = 2.</summary>
    private void DrawBohr(DrawingContext dc, Rect r)
    {
        if (r.Height < 120) return;
        var sv = CultureInfo.GetCultureInfo("sv-SE");
        var axis = Color.FromRgb(142, 153, 184);
        dc.DrawText(T("Var kommer linjerna ifrån? Energinivåer i väteatomen", 12, Color.FromRgb(232, 236, 248), true), new Point(r.Left, r.Top));
        var area = new Rect(r.Left + 130, r.Top + 26, Math.Min(r.Width - 140, 560), r.Height - 32);
        // Visa nivåerna från −3,6 eV (n = 2) till 0 eV, så att Balmerhoppen syns tydligt.
        double eMin = -3.7, eMax = 0.1;
        double Y(double e) => area.Bottom - (e - eMin) / (eMax - eMin) * area.Height;
        for (int n = 2; n <= 7; n++)
        {
            double e = -13.6 / (n * n);
            double y = Y(e);
            dc.DrawLine(Pn(A(Colors.White, n == 2 ? 0.9 : 0.6), n == 2 ? 2 : 1.2), new Point(area.Left, y), new Point(area.Right, y));
            var ft = T($"n = {n}   {e.ToString("0.00", sv)} eV", 10.5, axis);
            dc.DrawText(ft, new Point(r.Left, y - ft.Height / 2));
        }
        dc.DrawLine(Pn(A(Colors.White, 0.4), 1, dash: true), new Point(area.Left, Y(0)), new Point(area.Right, Y(0)));
        dc.DrawText(T("0 eV – elektronen lämnar atomen (jonisation)", 10.5, axis), new Point(area.Left + 4, Y(0) - 16));

        // Balmerövergångar n → 2: 1/λ = R·(1/2² − 1/n²)
        const double rydberg = 1.0967758e7; // per meter (väte)
        for (int n = 3; n <= 6; n++)
        {
            double lambdaNm = 1e9 / (rydberg * (0.25 - 1.0 / (n * n)));
            double x = area.Left + 60 + (n - 3) * Math.Min(110, (area.Width - 80) / 4);
            var col = BlackbodyCanvas.Wavelength(lambdaNm);
            var top = new Point(x, Y(-13.6 / (n * n)));
            var bot = new Point(x, Y(-3.4));
            dc.DrawLine(Pn(col, 3), top, bot);
            dc.DrawLine(Pn(col, 3), bot, new Point(bot.X - 6, bot.Y - 9));
            dc.DrawLine(Pn(col, 3), bot, new Point(bot.X + 6, bot.Y - 9));
            var ft = T($"{n}→2: {lambdaNm.ToString("0.0", sv)} nm", 11, col, true);
            dc.DrawText(ft, new Point(x + 6, (top.Y + bot.Y) / 2 - ft.Height / 2));
        }
    }
}
