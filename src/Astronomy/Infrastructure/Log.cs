using System.Text;

namespace Astronomy.Infrastructure;

/// <summary>
/// Enkel logg i %LocalAppData%\Astronomy\logg.txt. Används för oväntade fel, så att det går att se
/// vad som hände i efterhand. Filen hålls liten: blir den större än 512 kB sparas den som logg-gammal.txt.
/// </summary>
public static class Log
{
    private const long MaxBytes = 512 * 1024;
    private static readonly object Gate = new();

    public static string FilePath => Path.Combine(AppInfo.DataFolder, "logg.txt");

    public static void Info(string message) => Write("INFO", message, null);

    public static void Error(string message, Exception? ex = null) => Write("FEL ", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            var sb = new StringBuilder();
            sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("  ").Append(level).Append("  ")
              .Append(AppInfo.DisplayVersion).Append("  ").AppendLine(message);
            if (ex is not null) sb.AppendLine(ex.ToString()).AppendLine();

            lock (Gate)
            {
                var path = FilePath;
                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                {
                    var old = Path.Combine(AppInfo.DataFolder, "logg-gammal.txt");
                    File.Copy(path, old, overwrite: true);
                    File.Delete(path);
                }
                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // Loggen får aldrig orsaka nya fel.
        }
    }
}
