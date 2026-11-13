using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Astronomy.Services;

/// <summary>En ny version som kan installeras.</summary>
public sealed class UpdateInfo
{
    public required string Version { get; init; }
    public required string DownloadUrl { get; init; }
    public string Notes { get; init; } = "";
    public string PageUrl { get; init; } = "";
}

/// <summary>
/// Letar efter nya versioner och installerar dem (samma lösning som i NetTester, CaptureScreen, IPTV Player och Looper2).
/// <list type="bullet">
/// <item>Standard: versionsfilen på rolfit.se:
/// <c>{ "version": "1.3.0", "url": "https://rolfit.se/program/astronomy/Astronomy-Setup-1.3.0.exe", "notes": "…" }</c>.</item>
/// <item>Reserv: senaste releasen på GitHub (repot är öppet).</item>
/// <item>Om en egen adress är inställd används den i stället (versionsfil eller GitHub-release).</item>
/// </list>
/// Installationen sker med installationsprogrammet i tyst läge; programmet stängs under tiden och startar sedan igen.
/// </summary>
public static class Updater
{
    public const string RolfIT = "https://rolfit.se/program/astronomy/version.json";
    public const string GitHub = "https://api.github.com/repos/rolftorgersen-droid/Astronomy/releases/latest";

    private const string SetupPrefix = "Astronomy-Setup";

    private static string DownloadFolder => Path.Combine(AppInfo.DataFolder, "uppdatering");

    /// <summary>Var programmet letar, i tur och ordning.</summary>
    private static IEnumerable<string> Sources =>
        string.IsNullOrWhiteSpace(AppSettings.Current.UpdateUrl)
            ? new[] { RolfIT, GitHub }
            : new[] { AppSettings.Current.UpdateUrl.Trim() };

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Astronomy", AppInfo.Version));
        return http;
    }

    /// <summary>Jämför versionsnummer som "1.3.1" (ett eventuellt "v" och tillägg som "-beta" ignoreras).</summary>
    public static bool IsNewer(string candidate, string current) => Parse(candidate) > Parse(current);

    private static Version Parse(string v)
    {
        v = v.Trim().TrimStart('v', 'V');
        var dash = v.IndexOfAny(['-', '+', ' ']);
        if (dash >= 0) v = v[..dash];
        return System.Version.TryParse(v, out var ver) ? ver : new Version(0, 0);
    }

    /// <summary>
    /// Hämtar uppgifter om senaste versionen. Returnerar null om det inte finns någon nyare.
    /// Kastar ett fel med en begriplig text om kontrollen inte gick att göra.
    /// </summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        Exception? last = null;
        foreach (var source in Sources)
        {
            try
            {
                return await CheckSourceAsync(source, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        throw new InvalidOperationException("Ingen versionsinformation kunde hämtas. " + (last?.Message ?? ""));
    }

    private static async Task<UpdateInfo?> CheckSourceAsync(string source, CancellationToken ct)
    {
        using var http = CreateClient(TimeSpan.FromSeconds(20));
        using var resp = await http.GetAsync(source + (source.Contains('?') ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks, ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            throw new InvalidOperationException("Versionsfilen finns inte (än).");
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;

        UpdateInfo? info;
        if (root.TryGetProperty("tag_name", out var tag))
        {
            // GitHub: välj installationsfilen bland releasens filer.
            string? url = null;
            if (root.TryGetProperty("assets", out var assets))
            {
                foreach (var a in assets.EnumerateArray())
                {
                    var name = a.GetProperty("name").GetString() ?? "";
                    if (name.StartsWith(SetupPrefix, StringComparison.OrdinalIgnoreCase) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        url = a.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }
            if (url is null) return null;
            info = new UpdateInfo
            {
                Version = (tag.GetString() ?? "").TrimStart('v'),
                DownloadUrl = url,
                Notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "",
                PageUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "",
            };
        }
        else
        {
            // Egen versionsfil (rolfit.se).
            info = new UpdateInfo
            {
                Version = root.GetProperty("version").GetString() ?? "",
                DownloadUrl = root.GetProperty("url").GetString() ?? "",
                Notes = root.TryGetProperty("notes", out var n) ? n.GetString() ?? "" : "",
                PageUrl = root.TryGetProperty("page", out var pg) ? pg.GetString() ?? "" : "",
            };
        }

        if (string.IsNullOrEmpty(info.DownloadUrl) || !info.DownloadUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;
        return IsNewer(info.Version, AppInfo.Version) ? info : null;
    }

    /// <summary>Laddar ner installationsfilen och kontrollerar att det är ett Windows-program.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<(double Fraction, string Text)> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(DownloadFolder);
        RemoveDownloads();
        var file = Path.Combine(DownloadFolder, $"{SetupPrefix}-{info.Version}.exe");

        using var http = CreateClient(TimeSpan.FromMinutes(30));
        using var resp = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? -1;
        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(file))
        {
            var buffer = new byte[1 << 16];
            long read = 0;
            int n;
            var sw = Stopwatch.StartNew();
            while ((n = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                read += n;
                if (sw.ElapsedMilliseconds > 150)
                {
                    sw.Restart();
                    var mb = read / 1048576.0;
                    progress.Report(total > 0
                        ? (read / (double)total, $"Laddar ner … {mb:0} av {total / 1048576.0:0} MB")
                        : (0, $"Laddar ner … {mb:0} MB"));
                }
            }
        }

        // En installationsfil är ett Windows-program ("MZ" först) och inte en felsida.
        var head = new byte[2];
        await using (var fs = File.OpenRead(file)) _ = await fs.ReadAsync(head, ct);
        if (new FileInfo(file).Length < 1_000_000 || head[0] != (byte)'M' || head[1] != (byte)'Z')
        {
            File.Delete(file);
            throw new InvalidOperationException("Filen som laddades ner är inte en installationsfil.");
        }
        progress.Report((1, "Klart"));
        return file;
    }

    /// <summary>Tar bort installationsfiler från tidigare uppdateringar (de kan vara stora).</summary>
    public static void RemoveDownloads()
    {
        try
        {
            if (!Directory.Exists(DownloadFolder)) return;
            foreach (var old in Directory.GetFiles(DownloadFolder))
                try { File.Delete(old); } catch { /* används */ }
        }
        catch { /* inte kritiskt */ }
    }

    /// <summary>
    /// Startar installationen i tyst läge och avslutar programmet. Installationsprogrammet startar
    /// Astronomy igen när det är klart. Inställningar finns kvar.
    /// </summary>
    public static void InstallAndExit(string setupFile)
    {
        AppSettings.Current.Save();
        var psi = new ProcessStartInfo(setupFile)
        {
            UseShellExecute = true,
            Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS",
        };
        Process.Start(psi);
        Environment.Exit(0);
    }
}
