using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Controls;

/// <summary>Gemensamma ritverktyg för kosmologisidorna.</summary>
public abstract class CosmosCanvasBase : FrameworkElement
{
    protected static readonly CultureInfo Sv = new("sv-SE");
    protected CosmosCanvasBase() => ClipToBounds = true;

    protected static Color A(Color c, double a) => Color.FromArgb((byte)Math.Clamp(a * 255, 0, 255), c.R, c.G, c.B);
    protected static SolidColorBrush S(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    protected static Pen Pn(Color c, double w, bool dash = false)
    {
        var p = new Pen(S(c), w);
        if (dash) p.DashStyle = new DashStyle([4, 4], 0);
        p.Freeze();
        return p;
    }
    protected FormattedText T(string s, double size, Color c, bool bold = false) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, S(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected static readonly Color Muted = Color.FromRgb(142, 153, 184);
    protected static readonly Color Accent = Color.FromRgb(34, 211, 238);

    // Animation medan kontrollen syns
    private bool _animating;
    protected void Animate(bool on)
    {
        if (on && IsVisible && !_animating) { CompositionTarget.Rendering += OnFrame; _animating = true; }
        else if ((!on || !IsVisible) && _animating) { CompositionTarget.Rendering -= OnFrame; _animating = false; }
    }
    private void OnFrame(object? sender, EventArgs e) => InvalidateVisual();
}

// =========================================================================
//  Universums skala
// =========================================================================

/// <summary>Från jorden till hela det observerbara universum – en logaritmisk resa i tiopotenser.</summary>
public sealed class ScaleCanvas : CosmosCanvasBase
{
    public sealed record Landmark(string Name, double DiameterM, string About);

    public static readonly Landmark[] Landmarks =
    [
        new("Jorden", 1.2742e7, "Vår planet, 12 742 km i diameter."),
        new("Månens bana", 7.688e8, "Månen kretsar 384 400 km bort – 30 jorddiametrar. Ljuset tar 1,3 sekunder."),
        new("Solen", 1.3927e9, "Solen är 109 gånger större än jorden. Över en miljon jordar skulle få plats i den."),
        new("Jordens bana", 2.992e11, "1 AU = 150 miljoner km. Ljuset från solen tar 8 minuter och 20 sekunder."),
        new("Jupiters bana", 1.557e12, "Jupiter går runt solen på 5,2 AU:s avstånd."),
        new("Neptunus bana", 9.0e12, "Den yttersta planeten, 30 AU från solen. Ljuset tar fyra timmar."),
        new("Voyager 1", 5.1e13, "Det mest avlägsna människan har skickat: ≈ 170 AU bort år 2026, efter 49 års färd."),
        new("Oorts moln", 3.0e15 * 10, "Ett moln av isiga kometkärnor långt ut, upp till ≈ 100 000 AU – nästan halvvägs till närmaste stjärna."),
        new("Alfa Centauri", 8.27e16, "Närmaste stjärnsystemet, 4,37 ljusår bort. Med dagens rymdsonder tar resan ≈ 75 000 år."),
        new("Stjärnorna inom 50 ljusår", 9.5e17, "Här finns ungefär 2 000 stjärnor – de flesta röda dvärgar som är för svaga för blotta ögat."),
        new("Vintergatan", 9.46e20, "Vår galax: 100 000 ljusår tvärs över, 100–400 miljarder stjärnor. Solen ligger 26 000 ljusår från centrum."),
        new("Lokala gruppen", 9.46e22, "Vintergatan, Andromedagalaxen, Triangelgalaxen och ett åttiotal små galaxer, inom ≈ 10 miljoner ljusår."),
        new("Virgohopen", 1.0e24, "En hop med över 1 000 galaxer, 54 miljoner ljusår bort. Den drar Lokala gruppen mot sig."),
        new("Laniakea", 4.9e24, "Superhopen vi tillhör: ≈ 100 000 galaxer över 520 miljoner ljusår. Namnet är hawaiiska för \"omätlig himmel\"."),
        new("Observerbara universum", 8.8e26, "93 miljarder ljusår tvärs över – längre än 2 · 13,8 miljarder ljusår, eftersom rymden har expanderat medan ljuset var på väg. Här finns ≈ 2 000 miljarder galaxer."),
    ];

    private double _log = 7.3;
    /// <summary>Bildens bredd i meter, som tiologaritm.</summary>
    public double LogWidth { get => _log; set { _log = value; InvalidateVisual(); } }

    public static string FormatLength(double m)
    {
        const double ly = 9.4607e15, au = 1.496e11;
        return m switch
        {
            >= 1e9 * ly => $"{(m / ly / 1e9).ToString("0.#", Sv)} miljarder ljusår",
            >= 1e6 * ly => $"{(m / ly / 1e6).ToString("0.#", Sv)} miljoner ljusår",
            >= 0.5 * ly => $"{(m / ly).ToString(m / ly < 100 ? "0.#" : "N0", Sv)} ljusår",
            >= 1000 * au => $"{(m / au).ToString("N0", Sv)} AU",
            >= 0.1 * au => $"{(m / au).ToString("0.##", Sv)} AU ({(m / 1e9).ToString("N0", Sv)} miljoner km)",
            _ => $"{(m / 1000).ToString("N0", Sv)} km",
        };
    }

    public static string LightTime(double m)
    {
        double s = m / 299_792_458.0;
        return s switch
        {
            < 60 => $"{s.ToString("0.##", Sv)} sekunder",
            < 3600 => $"{(s / 60).ToString("0.#", Sv)} minuter",
            < 86400 * 2 => $"{(s / 3600).ToString("0.#", Sv)} timmar",
            < 3.156e7 => $"{(s / 86400).ToString("0", Sv)} dygn",
            < 3.156e7 * 1e6 => $"{(s / 3.156e7).ToString("N0", Sv)} år",
            < 3.156e7 * 1e9 => $"{(s / 3.156e7 / 1e6).ToString("N0", Sv)} miljoner år",
            _ => $"{(s / 3.156e7 / 1e9).ToString("0.#", Sv)} miljarder år",
        };
    }

    protected override void OnRender(DrawingContext dc)
    {
        var b = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(3, 5, 12)), null, b);
        if (b.Width < 100) return;
        var c = new Point(b.Width / 2, b.Height / 2);
        double viewW = Math.Pow(10, _log);
        double pxPerM = Math.Min(b.Width, b.Height) * 0.9 / viewW;

        var rnd = new Random(5);
        for (int i = 0; i < 120; i++)
            dc.DrawEllipse(S(A(Colors.White, 0.15 + rnd.NextDouble() * 0.35)), null, new Point(rnd.NextDouble() * b.Width, rnd.NextDouble() * b.Height), 0.7, 0.7);

        foreach (var lm in Landmarks)
        {
            double r = lm.DiameterM / 2 * pxPerM;
            if (r < 3 || r > b.Width * 3) continue;
            double fade = r < 12 ? r / 12 : r > b.Width * 0.8 ? Math.Max(0.15, 1 - (r - b.Width * 0.8) / (b.Width * 2)) : 1;
            switch (lm.Name)
            {
                case "Jorden":
                    // Riktig jordkarta på ett klot: polen lutar mot oss så att Europa syns, solen från vänster.
                    double tiltE = 25 * AstroMath.Deg;
                    var poleE = new Vec3(0, Math.Cos(tiltE), Math.Sin(tiltE));
                    var sunE = new Vec3(-0.75, 0.25, 0.6).Normalized();
                    if (SphereTextures.DrawPlanet(dc, "earth", c, r, new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1), poleE, sunE, false))
                    {
                        if (r > 6) PlanetRenderer.EarthGlow(dc, c, r);
                    }
                    else
                    {
                        var eg = new RadialGradientBrush(Color.FromRgb(120, 180, 255), Color.FromRgb(30, 80, 170)) { GradientOrigin = new Point(0.35, 0.35) };
                        eg.Freeze();
                        dc.DrawEllipse(eg, null, c, r, r);
                    }
                    break;
                case "Solen":
                    var sunC = new Point(c.X + (_log < 9.6 ? b.Width * 0.3 : 0), c.Y);
                    if (!SphereTextures.DrawStar(dc, sunC, r, Color.FromRgb(255, 226, 170), 1.0, 1, sunColors: true))
                    {
                        var sg = new RadialGradientBrush(Color.FromRgb(255, 250, 220), Color.FromRgb(255, 190, 70));
                        sg.Freeze();
                        dc.DrawEllipse(sg, null, sunC, r, r);
                    }
                    break;
                case "Vintergatan":
                    var mw = new RadialGradientBrush(A(Color.FromRgb(255, 240, 200), 0.55 * fade), A(Color.FromRgb(140, 160, 230), 0));
                    mw.Freeze();
                    dc.DrawEllipse(mw, null, c, r, r * 0.35);
                    dc.DrawEllipse(null, Pn(A(Color.FromRgb(200, 200, 255), 0.6 * fade), 1.2), c, r, r);
                    break;
                default:
                    dc.DrawEllipse(null, Pn(A(Accent, 0.6 * fade), 1.4, dash: lm.Name.Contains("bana") || lm.Name == "Voyager 1"), c, r, r);
                    break;
            }
            if (lm.Name != "Solen" || _log >= 9.6)
            {
                var ft = T(lm.Name, 12.5, A(Colors.White, 0.9 * fade), true);
                double ly = lm.Name == "Jorden" ? c.Y + r + 6 : c.Y - r - ft.Height - 2;
                if (ly > 4 && ly < b.Height - 20) dc.DrawText(ft, new Point(c.X - ft.Width / 2, ly));
            }
        }

        // Skalstock
        double bar = viewW / 4;
        double barPx = bar * pxPerM;
        var p0 = new Point(20, b.Height - 30);
        dc.DrawLine(Pn(Colors.White, 2), p0, new Point(p0.X + barPx, p0.Y));
        dc.DrawLine(Pn(Colors.White, 2), p0, new Point(p0.X, p0.Y - 6));
        dc.DrawLine(Pn(Colors.White, 2), new Point(p0.X + barPx, p0.Y), new Point(p0.X + barPx, p0.Y - 6));
        dc.DrawText(T(FormatLength(bar), 12, Colors.White, true), new Point(p0.X, p0.Y + 4));
        var top = T($"Bildens bredd: {FormatLength(viewW)} · ljuset tar {LightTime(viewW)} på sig", 13, Colors.White, true);
        dc.DrawText(top, new Point(14, 12));
        var pow = T($"10^{_log.ToString("0.0", Sv)} meter", 12, Muted);
        dc.DrawText(pow, new Point(14, 32));
    }
}

// =========================================================================
//  Big Bang – tidslinje
// =========================================================================

public sealed record CosmicEpoch(double Seconds, string Name, string Temperature, string Text);

/// <summary>Universums historia på en logaritmisk tidsaxel, från Plancktiden till i dag.</summary>
public sealed class TimelineCanvas : CosmosCanvasBase
{
    private const double Year = 3.156e7;

    public static readonly CosmicEpoch[] Epochs =
    [
        new(1e-43, "Plancktiden", "≈ 10³² K",
            "Så långt tillbaka fungerar dagens fysik. Gravitationen och kvantmekaniken går inte att förena här – vi vet inte vad som hände, eller om \"före\" ens betyder något."),
        new(1e-36, "Inflationen", "≈ 10²⁸ K",
            "På en bråkdel av en sekund växte universum minst 10²⁶ gånger. Små kvantfluktuationer blåstes upp och blev fröna till galaxer. Inflationen förklarar varför universum ser likadant ut åt alla håll."),
        new(1e-12, "Kvarksoppan", "≈ 10¹⁵ K",
            "Universum är en het soppa av kvarkar, elektroner, fotoner och neutriner. Naturkrafterna har skilts åt till de fyra vi känner i dag."),
        new(1e-6, "Protoner och neutroner bildas", "≈ 10¹³ K",
            "Det har svalnat så mycket att kvarkarna binds ihop tre och tre till protoner och neutroner."),
        new(180, "De första atomkärnorna", "≈ 10⁹ K",
            "Under de första tre minuterna slogs protoner och neutroner ihop till helium. Resultatet – 75 % väte och 25 % helium – stämmer exakt med vad vi mäter i de äldsta stjärnorna. Ett av de starkaste bevisen för Big Bang."),
        new(47_000 * Year, "Materien tar över", "≈ 9 000 K",
            "Före detta dominerade strålningen universums energi, efter detta materien. Gravitationen kan nu börja samla materia i klumpar."),
        new(380_000 * Year, "Universum blir genomskinligt", "≈ 3 000 K",
            "Elektronerna fångas in av atomkärnorna och bildar neutrala atomer. Ljuset kan för första gången färdas fritt – det ljuset ser vi i dag som den kosmiska bakgrundsstrålningen, sträckt 1 100 gånger till mikrovågor."),
        new(100e6 * Year, "De mörka åldrarna", "≈ 80 K",
            "Inga stjärnor finns ännu. Universum består av mörk gas som långsamt dras ihop av gravitationen kring klumpar av mörk materia."),
        new(200e6 * Year, "De första stjärnorna", "≈ 50 K",
            "Enorma stjärnor av rent väte och helium tänds, kanske hundratals solmassor. När de exploderar sprids de första tunga grundämnena. James Webb-teleskopet har sett galaxer från bara ≈ 300 miljoner år efter Big Bang."),
        new(1e9 * Year, "Galaxerna växer", "≈ 20 K",
            "Ultraviolett ljus från de första galaxerna har joniserat om gasen mellan galaxerna. Galaxer slås ihop och växer; kvasarer lyser kring supermassiva svarta hål."),
        new(9.2e9 * Year, "Solsystemet bildas", "≈ 4 K",
            "Ett gasmoln i Vintergatan, berikat med grundämnen från tidigare stjärngenerationer, faller ihop och bildar solen och planeterna för 4,6 miljarder år sedan."),
        new(13.8e9 * Year, "I dag", "2,725 K",
            "Universum är 13,8 miljarder år gammalt. Expansionen accelererar, driven av mörk energi. Bakgrundsstrålningen har svalnat till 2,725 K."),
    ];

    private int _selected = Epochs.Length - 1;
    public int Selected { get => _selected; set { _selected = Math.Clamp(value, 0, Epochs.Length - 1); InvalidateVisual(); SelectionChanged?.Invoke(_selected); } }
    public event Action<int>? SelectionChanged;

    private const double LMin = -44, LMax = 18.0;
    private Rect _axis;
    private double X(double sec) => _axis.Left + (Math.Log10(sec) - LMin) / (LMax - LMin) * _axis.Width;

    protected override void OnRender(DrawingContext dc)
    {
        var b = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(3, 5, 12)), null, b);
        if (b.Width < 200) return;
        _axis = new Rect(40, b.Height * 0.55, b.Width - 80, 6);

        // Färgad axel: från vitglödande till kallt mörkt
        var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 255), 0));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(255, 210, 120), 0.45));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(255, 120, 60), 0.75));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(60, 40, 90), 0.86));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(70, 120, 220), 1));
        grad.Freeze();
        dc.DrawRoundedRectangle(grad, null, _axis, 3, 3);

        // Tidsmarkeringar
        (double Sec, string Label)[] ticks = [(1e-40, "10⁻⁴⁰ s"), (1e-30, "10⁻³⁰ s"), (1e-20, "10⁻²⁰ s"), (1e-10, "10⁻¹⁰ s"), (1, "1 s"), (Year, "1 år"), (1e6 * Year, "1 miljon år"), (1e9 * Year, "1 miljard år")];
        foreach (var (sec, label) in ticks)
        {
            double x = X(sec);
            dc.DrawLine(Pn(A(Muted, 0.6), 1), new Point(x, _axis.Bottom + 2), new Point(x, _axis.Bottom + 8));
            var ft = T(label, 10.5, Muted);
            dc.DrawText(ft, new Point(x - ft.Width / 2, _axis.Bottom + 10));
        }

        // Epoker, omväxlande ovanför och under axeln
        for (int i = 0; i < Epochs.Length; i++)
        {
            var e = Epochs[i];
            double x = X(e.Seconds);
            bool up = i % 2 == 0;
            bool sel = i == _selected;
            var col = sel ? Accent : Color.FromRgb(200, 210, 240);
            double y0 = up ? _axis.Top - 6 : _axis.Bottom + 30;
            double y1 = up ? _axis.Top - 40 - (i % 4 == 0 ? 34 : 0) : _axis.Bottom + 64 + (i % 4 == 1 ? 34 : 0);
            dc.DrawLine(Pn(A(col, sel ? 1 : 0.5), sel ? 2 : 1), new Point(x, y0), new Point(x, y1));
            dc.DrawEllipse(S(col), null, new Point(x, _axis.Top + 3), sel ? 6 : 4, sel ? 6 : 4);
            var ft = T(e.Name, sel ? 13 : 11.5, col, sel);
            double tx = Math.Clamp(x - ft.Width / 2, 4, b.Width - ft.Width - 4);
            dc.DrawText(ft, new Point(tx, up ? y1 - ft.Height - 2 : y1 + 2));
            _hit[i] = new Rect(tx - 4, (up ? y1 - ft.Height - 2 : y1) - 4, ft.Width + 8, ft.Height + 8);
        }

        var title = T("Tid efter Big Bang (logaritmisk skala – varje steg är tio gånger längre)", 12, Muted, true);
        dc.DrawText(title, new Point(40, 14));
    }

    private readonly Rect[] _hit = new Rect[Epochs.Length];

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var p = e.GetPosition(this);
        for (int i = 0; i < _hit.Length; i++)
            if (_hit[i].Contains(p) || Math.Abs(X(Epochs[i].Seconds) - p.X) < 8 && Math.Abs(p.Y - _axis.Top) < 20) { Selected = i; return; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = e.GetPosition(this);
        Cursor = _hit.Any(h => h.Contains(p)) ? Cursors.Hand : Cursors.Arrow;
    }
}

// =========================================================================
//  Expansionen: Hubblediagram och expanderande rutnät
// =========================================================================

public sealed class ExpansionCanvas : CosmosCanvasBase
{
    // Ungefärliga avstånd (megaparsek) och flykthastigheter (km/s) för galaxhopar.
    public static readonly (string Name, double Mpc, double Kms)[] Galaxies =
    [
        ("Virgohopen", 16.5, 1100), ("Fornaxhopen", 19, 1380), ("Centaurushopen", 47, 3400), ("Hydrahopen", 51, 3780),
        ("Perseushopen", 75, 5370), ("Comahopen", 100, 6930), ("Abell 2199", 130, 9100), ("Herkuleshopen", 150, 11000),
    ];

    private double _h0 = 70;
    public double H0 { get => _h0; set { _h0 = value; InvalidateVisual(); } }

    private readonly DateTime _start = DateTime.UtcNow;
    private int _ref = 12;

    public ExpansionCanvas()
    {
        IsVisibleChanged += (_, _) => Animate(IsVisible);
    }

    /// <summary>Bästa H₀ (minsta kvadrat genom origo).</summary>
    public static double FitH0() => Galaxies.Sum(g => g.Mpc * g.Kms) / Galaxies.Sum(g => g.Mpc * g.Mpc);

    protected override void OnRender(DrawingContext dc)
    {
        var b = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(3, 5, 12)), null, b);
        if (b.Width < 300) return;

        // --- Vänster: Hubblediagram
        var plot = new Rect(70, 30, b.Width * 0.5 - 100, b.Height - 90);
        dc.DrawRectangle(S(Color.FromRgb(7, 10, 22)), Pn(Color.FromRgb(38, 48, 79), 1), plot);
        double xMax = 170, yMax = 13000;
        Point P(double mpc, double v) => new(plot.Left + mpc / xMax * plot.Width, plot.Bottom - v / yMax * plot.Height);
        for (int mpc = 0; mpc <= 150; mpc += 50)
        {
            var ft = T($"{mpc}", 10.5, Muted);
            dc.DrawText(ft, new Point(P(mpc, 0).X - ft.Width / 2, plot.Bottom + 4));
        }
        for (int v = 0; v <= 12000; v += 4000)
        {
            var ft = T(v.ToString("N0", Sv), 10.5, Muted);
            dc.DrawText(ft, new Point(plot.Left - ft.Width - 6, P(0, v).Y - ft.Height / 2));
        }
        dc.DrawText(T("Avstånd (megaparsek, 1 Mpc = 3,26 miljoner ljusår)", 11, Muted, true), new Point(plot.Left, plot.Bottom + 20));
        dc.DrawText(T("Hastighet bort från oss (km/s)", 11, Muted, true), new Point(plot.Left, plot.Top - 22));

        dc.DrawLine(Pn(Accent, 2), P(0, 0), P(Math.Min(xMax, yMax / _h0), Math.Min(yMax, _h0 * xMax)));
        double fit = FitH0();
        dc.DrawLine(Pn(A(Colors.White, 0.35), 1, dash: true), P(0, 0), P(Math.Min(xMax, yMax / fit), Math.Min(yMax, fit * xMax)));
        foreach (var (name, mpc, kms) in Galaxies)
        {
            var p = P(mpc, kms);
            dc.DrawEllipse(S(Color.FromRgb(255, 190, 120)), null, p, 4.5, 4.5);
            dc.DrawText(T(name, 10.5, A(Colors.White, 0.8)), new Point(p.X + 7, p.Y - 7));
        }
        var hText = T($"v = H₀ · d   med H₀ = {_h0.ToString("0", Sv)} km/s/Mpc", 13, Accent, true);
        dc.DrawText(hText, new Point(plot.Left + 10, plot.Top + 10));

        // --- Höger: expanderande rutnät
        var area = new Rect(b.Width * 0.5 + 10, 30, b.Width * 0.5 - 30, b.Height - 90);
        dc.PushClip(new RectangleGeometry(area));
        dc.DrawRectangle(S(Color.FromRgb(7, 10, 22)), null, area);
        double t = (DateTime.UtcNow - _start).TotalSeconds;
        double a = 1 + 0.6 * (0.5 - 0.5 * Math.Cos(t * 2 * Math.PI / 8)); // skalfaktor 1 → 1,6 → 1
        double da = 0.6 * 0.5 * Math.Sin(t * 2 * Math.PI / 8) * 2 * Math.PI / 8;
        var c = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        double spacing = Math.Min(area.Width, area.Height) / 9;
        var refPos = Galaxy(_ref, c, spacing, a);
        for (int i = 0; i < 25; i++)
        {
            var p = Galaxy(i, c, spacing, a);
            if (i != _ref && da > 0)
            {
                var dv = (p - refPos) * (da / a) * 6;
                if (dv.Length > 2) Arrow(dc, p, p + dv, A(Accent, 0.7));
            }
            dc.DrawEllipse(S(i == _ref ? Color.FromRgb(250, 204, 21) : Color.FromRgb(200, 210, 255)), null, p, i == _ref ? 6 : 4, i == _ref ? 6 : 4);
        }
        dc.Pop();
        dc.DrawRectangle(null, Pn(Color.FromRgb(38, 48, 79), 1), area);
        var note = T("Klicka på en galax: från varje galax ser alla andra ut att fly – snabbare ju längre bort", 11, Muted, true);
        dc.DrawText(note, new Point(area.Left, area.Bottom + 6));
        dc.DrawText(T($"Rymden växer: skalfaktor a = {a.ToString("0.00", Sv)}", 11, Muted), new Point(area.Left, area.Top - 22));
        _area = area;
        _c = c;
        _spacing = spacing;
        _a = a;
    }

    private Rect _area;
    private Point _c;
    private double _spacing, _a = 1;

    private static Point Galaxy(int i, Point c, double spacing, double a)
    {
        int gx = i % 5 - 2, gy = i / 5 - 2;
        // Liten fast oregelbundenhet så att det ser ut som galaxer, inte ett rutnät
        double jx = Math.Sin(i * 12.9898) * 0.25, jy = Math.Cos(i * 78.233) * 0.25;
        return new Point(c.X + (gx + jx) * spacing * a, c.Y + (gy + jy) * spacing * a);
    }

    private static void Arrow(DrawingContext dc, Point a, Point b, Color c)
    {
        var pen = Pn(c, 1.5);
        dc.DrawLine(pen, a, b);
        var d = b - a;
        d.Normalize();
        var n = new Vector(-d.Y, d.X);
        dc.DrawLine(pen, b, b - d * 6 + n * 3.5);
        dc.DrawLine(pen, b, b - d * 6 - n * 3.5);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var p = e.GetPosition(this);
        if (!_area.Contains(p)) return;
        double best = 20;
        for (int i = 0; i < 25; i++)
        {
            double d = (Galaxy(i, _c, _spacing, _a) - p).Length;
            if (d < best) { best = d; _ref = i; }
        }
    }
}

// =========================================================================
//  Mörk materia: galaxens rotationskurva
// =========================================================================

public sealed class RotationCanvas : CosmosCanvasBase
{
    private bool _dark = true;
    public bool DarkMatter { get => _dark; set { _dark = value; InvalidateVisual(); } }

    private readonly DateTime _start = DateTime.UtcNow;

    public RotationCanvas()
    {
        IsVisibleChanged += (_, _) => Animate(IsVisible);
    }

    // Enkel modell av en galax som Vintergatan (r i kiloparsek, v i km/s)
    public static double VVisible(double r)
    {
        const double g = 4.302e-6; // G i kpc·(km/s)²/M☉
        r = Math.Max(r, 0.05);
        // Exponentiell skiva (9·10¹⁰ M☉, skalängd 3 kpc) – andel av massan innanför r – och en central utbuktning (Hernquist, 1,5·10¹⁰ M☉).
        double m = 1 - Math.Exp(-r / 3) * (1 + r / 3);
        double vDisk2 = g * 9e10 * m / r;
        double vBulge2 = g * 1.5e10 * r / Math.Pow(r + 0.6, 2);
        return Math.Sqrt(vDisk2 + vBulge2);
    }

    public static double VHalo(double r)
    {
        const double vInf = 170, rc = 6;
        return vInf * Math.Sqrt(Math.Max(0, 1 - rc / r * Math.Atan(r / rc)));
    }

    public double VTotal(double r) => _dark ? Math.Sqrt(VVisible(r) * VVisible(r) + VHalo(r) * VHalo(r)) : VVisible(r);

    protected override void OnRender(DrawingContext dc)
    {
        var b = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(S(Color.FromRgb(3, 5, 12)), null, b);
        if (b.Width < 300) return;

        // --- Vänster: galaxen ovanifrån, stjärnorna rör sig med fart enligt kurvan
        double side = Math.Min(b.Width * 0.45, b.Height - 40);
        var gc = new Point(20 + side / 2, b.Height / 2);
        double rMax = 30; // kpc
        double t = (DateTime.UtcNow - _start).TotalSeconds;
        var glow = new RadialGradientBrush(A(Color.FromRgb(255, 235, 190), 0.6), A(Color.FromRgb(120, 140, 220), 0));
        glow.Freeze();
        dc.DrawEllipse(glow, null, gc, side * 0.5, side * 0.5);
        var rnd = new Random(9);
        for (int i = 0; i < 260; i++)
        {
            double r = rMax * Math.Sqrt(rnd.NextDouble()) + 0.5;
            double ang0 = rnd.NextDouble() * Math.PI * 2;
            double omega = VTotal(r) / r * 0.004; // visningsfart (rad/s)
            double ang = ang0 + omega * t;
            var p = new Point(gc.X + Math.Cos(ang) * r / rMax * side / 2, gc.Y + Math.Sin(ang) * r / rMax * side / 2);
            dc.DrawEllipse(S(A(r < 4 ? Color.FromRgb(255, 225, 170) : Color.FromRgb(190, 205, 255), 0.85)), null, p, 1.3, 1.3);
        }
        // Två markerade stjärnor (inne och ute) för att jämföra varvtid
        foreach (var (r, col) in new[] { (8.0, Color.FromRgb(250, 204, 21)), (25.0, Color.FromRgb(248, 113, 113)) })
        {
            double ang = VTotal(r) / r * 0.004 * t;
            var p = new Point(gc.X + Math.Cos(ang) * r / rMax * side / 2, gc.Y + Math.Sin(ang) * r / rMax * side / 2);
            dc.DrawEllipse(null, Pn(A(col, 0.35), 1, dash: true), gc, r / rMax * side / 2, r / rMax * side / 2);
            dc.DrawEllipse(S(col), null, p, 4, 4);
        }
        if (_dark)
            dc.DrawEllipse(null, Pn(A(Color.FromRgb(167, 139, 250), 0.45), 2, dash: true), gc, side / 2 + 10, side / 2 + 10);
        dc.DrawText(T(_dark ? "Med mörk materia (lila: osynlig halo)" : "Bara synlig materia", 12, Colors.White, true), new Point(gc.X - side / 2, 10));

        // --- Höger: rotationskurvan
        var plot = new Rect(b.Width * 0.5 + 50, 40, b.Width * 0.5 - 80, b.Height - 100);
        dc.DrawRectangle(S(Color.FromRgb(7, 10, 22)), Pn(Color.FromRgb(38, 48, 79), 1), plot);
        double vMax = 300;
        Point P(double r, double v) => new(plot.Left + r / rMax * plot.Width, plot.Bottom - v / vMax * plot.Height);
        for (int v = 0; v <= 300; v += 100)
        {
            var ft = T(v.ToString(Sv), 10.5, Muted);
            dc.DrawText(ft, new Point(plot.Left - ft.Width - 6, P(0, v).Y - ft.Height / 2));
        }
        for (int r = 0; r <= 30; r += 10)
        {
            var ft = T($"{r * 3.26:0}k", 10.5, Muted);
            dc.DrawText(ft, new Point(P(r, 0).X - ft.Width / 2, plot.Bottom + 4));
        }
        dc.DrawText(T("Avstånd från centrum (tusen ljusår)", 11, Muted, true), new Point(plot.Left, plot.Bottom + 20));
        dc.DrawText(T("Fart runt centrum (km/s)", 11, Muted, true), new Point(plot.Left, plot.Top - 22));

        void Curve(Func<double, double> f, Pen pen)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(P(0.2, f(0.2)), false, false);
                for (double r = 0.4; r <= rMax; r += 0.2) ctx.LineTo(P(r, f(r)), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
        }
        Curve(VVisible, Pn(Color.FromRgb(255, 190, 120), 2, dash: !_dark ? false : true));
        if (_dark) Curve(VHalo, Pn(A(Color.FromRgb(167, 139, 250), 0.8), 1.5, dash: true));
        // "Uppmätta" värden: så ser det ut i verkligheten – en platt kurva.
        var rnd2 = new Random(4);
        for (double r = 3; r <= 28; r += 2.5)
        {
            double v = Math.Sqrt(VVisible(r) * VVisible(r) + VHalo(r) * VHalo(r)) + (rnd2.NextDouble() - 0.5) * 14;
            dc.DrawEllipse(S(Colors.White), null, P(r, v), 3.5, 3.5);
        }
        if (_dark) Curve(r => VTotal(r), Pn(Accent, 2.4));
        dc.DrawText(T("● uppmätt   — synlig materia" + (_dark ? "   — mörk materia   — totalt" : ""), 11, A(Colors.White, 0.8)), new Point(plot.Left + 8, plot.Top + 8));
    }
}
