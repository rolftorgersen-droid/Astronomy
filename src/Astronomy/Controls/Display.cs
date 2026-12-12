namespace Astronomy.Controls;

/// <summary>
/// Skärmens skalning (Windows "Skala", t.ex. 125 % eller 150 % på bärbara datorer). Bilder som räknas fram punkt för punkt
/// – planetytor, Vintergatan och nebulosor – görs i skärmens riktiga upplösning, annars förstoras de och blir suddiga.
/// </summary>
public static class Display
{
    private static double _scale = 1;

    /// <summary>Antal skärmpunkter per WPF-enhet (1,0 vid 100 %, 1,5 vid 150 %).</summary>
    public static double Scale
    {
        get => _scale;
        set => _scale = double.IsFinite(value) ? Math.Clamp(value, 1, 3) : 1;
    }
}
