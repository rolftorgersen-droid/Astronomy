using System.Reflection;

namespace Astronomy;

/// <summary>Versions- och produktinformation som läses från assemblyn (sätts i Directory.Build.props).</summary>
public static class AppInfo
{
    private static readonly Assembly Asm = typeof(AppInfo).Assembly;

    public static string Name => "Astronomy";

    /// <summary>Programmets källkod på GitHub.</summary>
    public const string Repository = "https://github.com/rolftorgersen-droid/Astronomy";

    /// <summary>Nedladdningssidan på rolfit.se.</summary>
    public const string DownloadPage = "https://rolfit.se/program/astronomy/";

    /// <summary>Här sparas inställningar, historik och logg: %LocalAppData%\Astronomy.</summary>
    public static string DataFolder
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Astronomy");
            try { Directory.CreateDirectory(dir); } catch { /* används ändå */ }
            return dir;
        }
    }

    /// <summary>T.ex. "1.0.0" eller "1.1.0-beta".</summary>
    public static string Version { get; } = ReadVersion();

    public static string DisplayVersion => $"v{Version}";

    public static string Copyright =>
        Asm.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? "";

    public static string Description =>
        Asm.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? "";

    public static DateTime BuildDate { get; } = ReadBuildDate();

    public static string Runtime =>
        System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;

    private static string ReadVersion()
    {
        var info = Asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            var plus = info.IndexOf('+');
            return plus >= 0 ? info[..plus] : info;
        }
        var v = Asm.GetName().Version;
        return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private static DateTime ReadBuildDate()
    {
        try
        {
            var path = Environment.ProcessPath;
            return string.IsNullOrEmpty(path) ? DateTime.Now : File.GetLastWriteTime(path);
        }
        catch
        {
            return DateTime.Now;
        }
    }
}
