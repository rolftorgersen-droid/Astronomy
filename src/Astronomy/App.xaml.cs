using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Astronomy.Infrastructure;

namespace Astronomy;

public partial class App : Application
{
    // Namnen gäller per Windows-användare (Local\), så två personer på samma dator kan köra var sitt Astronomy.
    private const string MutexName = @"Local\Astronomy-EnInstans-A57E0B21";
    private const string ShowEventName = @"Local\Astronomy-Visa-A57E0B21";

    private Mutex? _mutex;

    /// <summary>Programmet går igenom sidorna och sparar skärmbilder (för bygget), i stället för att startas som vanligt.</summary>
    public static bool ScreenshotMode { get; private set; }
    private EventWaitHandle? _showEvent;

    protected override void OnStartup(StartupEventArgs e)
    {
        int si = Array.IndexOf(e.Args, "--skarmbilder");
        if (si >= 0)
        {
            ScreenshotMode = true;
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string dir = si + 1 < e.Args.Length ? e.Args[si + 1] : "skarmbilder";
            DispatcherUnhandledException += (_, ex) => { Log.Error("Fel i skärmbildsläget", ex.Exception); ex.Handled = true; };
            _ = Dispatcher.InvokeAsync(() => Screenshots.RunAsync(dir));
            return;
        }

        // Bara ett Astronomy åt gången: startas det igen visas fönstret som redan är öppet.
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool first);
        if (!first)
        {
            try
            {
                using var show = EventWaitHandle.OpenExisting(ShowEventName);
                show.Set();
            }
            catch
            {
                // Det andra Astronomy håller på att starta eller stänga – ingen fara.
            }
            _mutex.Dispose();
            _mutex = null;
            Shutdown();
            return;
        }

        base.OnStartup(e);
        DispatcherUnhandledException += OnUiException;

        // Titelraden i temats färger (alla fönster): mörkblå som natthimlen, diskret kant.
        global::Astronomy.Infrastructure.ThemedTitleBar.AnvandForAllaFonster("SidebarBrush", "TextBrush", "BorderBrush", morkt: true);
        AppDomain.CurrentDomain.UnhandledException += OnFatalException;
        TaskScheduler.UnobservedTaskException += OnTaskException;

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        ListenForSecondStart(window);
    }

    /// <summary>Väntar i bakgrunden på att någon startar Astronomy en gång till, och visar då fönstret.</summary>
    private void ListenForSecondStart(Window window)
    {
        try
        {
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            _showEvent = showEvent;
            var thread = new Thread(() =>
            {
                try
                {
                    while (showEvent.WaitOne())
                        Dispatcher.BeginInvoke(() => Native.BringToFront(window));
                }
                catch
                {
                    // Händelsen stängdes när programmet avslutades.
                }
            })
            { IsBackground = true, Name = "Astronomy – visa fönster" };
            thread.Start();
        }
        catch (Exception ex)
        {
            Log.Error("Kunde inte lyssna efter en andra start", ex);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showEvent?.Dispose();
        try { _mutex?.ReleaseMutex(); } catch { /* ägs inte längre */ }
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private static void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Oväntat fel", e.Exception);
        MessageBox.Show($"Ett oväntat fel inträffade:\n\n{e.Exception.Message}\n\nFelet har sparats i loggen:\n{Log.FilePath}",
            $"{AppInfo.Name} {AppInfo.DisplayVersion}", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    /// <summary>Fel i en bakgrundsuppgift som ingen väntade på – loggas, programmet fortsätter.</summary>
    private static void OnTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error("Fel i bakgrunden", e.Exception);
        e.SetObserved();
    }

    /// <summary>Fel som stänger programmet – sparas i loggen så att det går att se vad som hände.</summary>
    private static void OnFatalException(object sender, UnhandledExceptionEventArgs e) =>
        Log.Error("Allvarligt fel – programmet stängs", e.ExceptionObject as Exception);
}
