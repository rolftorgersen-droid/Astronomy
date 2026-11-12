namespace Astronomy.Astro;

public sealed record City(string Name, double Lat, double Lon)
{
    public override string ToString() => Name;
}

public static class Cities
{
    /// <summary>Svenska städer (sorterade efter namn). Koordinaterna gäller stadens centrum.</summary>
    public static IReadOnlyList<City> All { get; } = new List<City>
    {
        new("Borås", 57.7210, 12.9401), new("Eskilstuna", 59.3717, 16.5077), new("Falun", 60.6065, 15.6355),
        new("Gävle", 60.6749, 17.1413), new("Göteborg", 57.7089, 11.9746), new("Halmstad", 56.6745, 12.8578),
        new("Helsingborg", 56.0465, 12.6945), new("Jönköping", 57.7826, 14.1618), new("Kalmar", 56.6634, 16.3568),
        new("Karlskrona", 56.1612, 15.5869), new("Karlstad", 59.4022, 13.5115), new("Kiruna", 67.8558, 20.2253),
        new("Kristianstad", 56.0294, 14.1567), new("Linköping", 58.4108, 15.6214), new("Luleå", 65.5848, 22.1547),
        new("Lund", 55.7047, 13.1910), new("Malmö", 55.6050, 13.0038), new("Norrköping", 58.5877, 16.1924),
        new("Skellefteå", 64.7507, 20.9528), new("Skövde", 58.3903, 13.8461), new("Stockholm", 59.3293, 18.0686),
        new("Sundsvall", 62.3908, 17.3069), new("Södertälje", 59.1955, 17.6253), new("Trollhättan", 58.2837, 12.2886),
        new("Uddevalla", 58.3498, 11.9356), new("Umeå", 63.8258, 20.2630), new("Uppsala", 59.8586, 17.6389),
        new("Visby", 57.6348, 18.2948), new("Vänersborg", 58.3807, 12.3234), new("Västerås", 59.6099, 16.5448),
        new("Växjö", 56.8777, 14.8091), new("Örebro", 59.2753, 15.2134), new("Örnsköldsvik", 63.2909, 18.7153),
        new("Östersund", 63.1792, 14.6357),
    }.OrderBy(c => c.Name, StringComparer.Create(new System.Globalization.CultureInfo("sv-SE"), false)).ToList();

    public static City Default => All.First(c => c.Name == "Stockholm");

    public static City Find(string? name) => All.FirstOrDefault(c => c.Name == name) ?? Default;
}
