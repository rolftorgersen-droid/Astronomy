using System.Text.RegularExpressions;
using System.Windows.Media;

namespace Astronomy.Astro;

/// <summary>Fysik för stjärnor: temperatur, färg, storlek och klassificering.</summary>
public static partial class StarPhysics
{
    public const double SunTemperature = 5772;

    /// <summary>Yttemperatur (K) från färgindex B−V (Ballesteros 2012).</summary>
    public static double TemperatureFromBV(double bv)
    {
        if (double.IsNaN(bv)) return double.NaN;
        bv = Math.Clamp(bv, -0.4, 2.0);
        return 4600 * (1 / (0.92 * bv + 1.7) + 1 / (0.92 * bv + 0.62));
    }

    /// <summary>Ungefärlig färg för en svartkropp med temperaturen T (K), som ögat uppfattar den.</summary>
    public static Color ColorFromTemperature(double t) => ColorFromTemperature(t, 0.45);

    /// <summary>Svartkroppsfärg blandad med en andel vitt (0 = full färg, som en stjärnyta på nära håll).</summary>
    public static Color ColorFromTemperature(double t, double white)
    {
        if (double.IsNaN(t)) return Colors.White;
        double k = Math.Clamp(t, 1000, 40000) / 100.0;
        double r, g, b;
        if (k <= 66)
        {
            r = 255;
            g = 99.4708025861 * Math.Log(k) - 161.1195681661;
            b = k <= 19 ? 0 : 138.5177312231 * Math.Log(k - 10) - 305.0447927307;
        }
        else
        {
            r = 329.698727446 * Math.Pow(k - 60, -0.1332047592);
            g = 288.1221695283 * Math.Pow(k - 60, -0.0755148492);
            b = 255;
        }
        // Stjärnor ser blekare ut än svartkroppsfärgen – blanda med vitt så att färgen blir lagom.
        byte Mix(double c) => (byte)Math.Clamp(c * (1 - white) + 255 * white, 0, 255);
        return Color.FromRgb(Mix(r), Mix(g), Mix(b));
    }

    /// <summary>
    /// Bolometrisk korrektion BC(T) (Flower 1996 med Torres 2010:s koefficienter): hur mycket av strålningen
    /// som ligger utanför det synliga V-bandet. Röda stjärnor strålar mest i infrarött och får stora negativa värden.
    /// </summary>
    public static double BolometricCorrection(double temp)
    {
        if (double.IsNaN(temp) || temp <= 0) return 0;
        double lt = Math.Log10(Math.Clamp(temp, 2000, 50000));
        if (lt < 3.70)
            return -0.190537291496456E+05 + 0.155144866764412E+05 * lt - 0.421278819301717E+04 * lt * lt + 0.381476328422343E+03 * lt * lt * lt;
        if (lt < 3.90)
            return -0.370510203809015E+05 + 0.385672629965804E+05 * lt - 0.150651486316025E+05 * lt * lt
                   + 0.261724637119416E+04 * Math.Pow(lt, 3) - 0.170623810323864E+03 * Math.Pow(lt, 4);
        return -0.118115450538963E+06 + 0.137145973583929E+06 * lt - 0.636233812100225E+05 * lt * lt
               + 0.147412923562646E+05 * Math.Pow(lt, 3) - 0.170587278406872E+04 * Math.Pow(lt, 4) + 0.788731721804990E+02 * Math.Pow(lt, 5);
    }

    /// <summary>
    /// Total utstrålning (bolometrisk luminositet) i solluminositeter, med även den osynliga strålningen:
    /// M_bol = M_V + BC, L / L☉ = 10^(−0,4·(M_bol − 4,74)). Faller tillbaka på katalogens visuella värde.
    /// </summary>
    public static double BolometricLuminosity(Star s, double temp)
    {
        double absMag = !double.IsNaN(s.AbsMag) ? s.AbsMag : s.DistPc > 0 ? s.Mag - 5 * Math.Log10(s.DistPc / 10) : double.NaN;
        if (double.IsNaN(absMag) || double.IsNaN(temp)) return s.Lum;
        return Math.Pow(10, -0.4 * (absMag + BolometricCorrection(temp) - 4.74));
    }

    /// <summary>Radie i solradier från luminositet och temperatur: L = 4πR²σT⁴ ⇒ R/R☉ = √(L/L☉)·(T☉/T)².</summary>
    public static double RadiusSolar(double lum, double temp)
    {
        if (double.IsNaN(lum) || double.IsNaN(temp) || lum <= 0 || temp <= 0) return double.NaN;
        return Math.Sqrt(lum) * Math.Pow(SunTemperature / temp, 2);
    }

    [GeneratedRegex(@"^(sd|d|D)?([OBAFGKMWCSL])([0-9.]*)\s*(0|Ia\+|Iab|Ia|Ib|III|II|IV|VI|V|I)?")]
    private static partial Regex SpectRegex();

    /// <summary>Spektralklass (O, B, A …) och luminositetsklass (I–V) ur spektraltypen.</summary>
    public static (string Class, string LumClass) ParseSpectrum(string spect)
    {
        if (string.IsNullOrWhiteSpace(spect)) return ("", "");
        var m = SpectRegex().Match(spect.Trim());
        if (!m.Success) return ("", "");
        string cls = m.Groups[2].Value;
        string lum = m.Groups[4].Value;
        if (m.Groups[1].Value is "D") return ("D", "");
        if (m.Groups[1].Value is "sd") lum = "VI";
        return (cls, lum);
    }

    public static string ClassDescription(string cls) => cls switch
    {
        "O" => "Klass O: mycket het, blå stjärna (över 30 000 K). Sällsynt, mycket massiv och kortlivad – bara några miljoner år.",
        "B" => "Klass B: blåvit stjärna (10 000–30 000 K). Massiv och mycket ljusstark.",
        "A" => "Klass A: vit stjärna (7 500–10 000 K). Spektrumet har mycket starka vätelinjer.",
        "F" => "Klass F: gulvit stjärna (6 000–7 500 K).",
        "G" => "Klass G: gul stjärna (5 200–6 000 K) – samma klass som solen.",
        "K" => "Klass K: orange stjärna (3 700–5 200 K).",
        "M" => "Klass M: röd stjärna (under 3 700 K). Röda dvärgar är de vanligaste stjärnorna i Vintergatan, men nästan alla är för svaga för blotta ögat.",
        "W" => "Wolf–Rayet-stjärna: extremt het och massiv stjärna som blåser bort sina yttre lager.",
        "C" => "Kolstjärna: sval röd jätte vars atmosfär är rik på kol.",
        "S" => "S-stjärna: sval jätte mellan klass M och kolstjärnorna.",
        "D" => "Vit dvärg: den heta, jordstora kärnan som blir kvar när en stjärna som solen har dött.",
        _ => "",
    };

    public static string LumClassDescription(string lum) => lum switch
    {
        "0" or "Ia+" => "Hyperjätte – bland de mest ljusstarka stjärnor som finns.",
        "Ia" or "Iab" or "Ib" or "I" => "Superjätte – en massiv stjärna i ett sent skede av livet. Slutar troligen som en supernova.",
        "II" => "Ljusstark jätte.",
        "III" => "Jätte – har gjort slut på vätet i kärnan och svällt upp. Solen blir en röd jätte om ungefär 5 miljarder år.",
        "IV" => "Underjätte – har just lämnat huvudserien och är på väg att bli en jätte.",
        "V" => "Huvudserien (dvärgstjärna) – fuserar väte till helium i kärnan, precis som solen. Här tillbringar stjärnor ungefär 90 % av sina liv.",
        "VI" => "Subdvärg – en gammal stjärna med lite tunga grundämnen.",
        _ => "",
    };

    public static string LumClassShort(string lum) => lum switch
    {
        "0" or "Ia+" => "hyperjätte",
        "Ia" or "Iab" or "Ib" or "I" => "superjätte",
        "II" => "ljusstark jätte",
        "III" => "jätte",
        "IV" => "underjätte",
        "V" => "huvudseriestjärna",
        "VI" => "subdvärg",
        _ => "",
    };
}
