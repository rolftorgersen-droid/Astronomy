using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Astronomy.Astro;
using Astronomy.Controls;
using Astronomy.Views;

namespace Astronomy.Infrastructure;

/// <summary>
/// Skärmbildsläge för bygget: <c>Astronomy.exe --skarmbilder &lt;mapp&gt;</c> går igenom sidorna och några
/// Flyg dit-resor, sparar en bild av var och en och avslutar. Så kan programmet granskas utan att någon sitter vid datorn.
/// </summary>
public static class Screenshots
{
    private static readonly StringBuilder LogText = new();
    private static string _dir = "";

    public static async Task RunAsync(string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(dir);
        try
        {
            var main = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0 };
            Application.Current.MainWindow = main;
            main.Show();
            main.Width = 1600; main.Height = 1000; main.Left = 0; main.Top = 0;
            await Wait(2500);

            var cityTz = TimeZoneInfo.Local;
            DateTime Local(int y, int mo, int d, int h) => TimeZoneInfo.ConvertTimeToUtc(new DateTime(y, mo, d, h, 0, 0, DateTimeKind.Unspecified), cityTz);

            // --- Himlen
            await Shot(main, "01_himlen_kvall", () => main.ShowSkyAt(Local(2027, 1, 15, 22), null));
            var star = (string name) => StarCatalog.Instance.Stars.FirstOrDefault(s => s.Proper == name);
            await Shot(main, "02_himlen_orion", () =>
            {
                main.ShowSkyAt(Local(2027, 1, 15, 22), star("Betelgeuse") is { } b ? new SkySelection(Star: b) : null);
                if (SkyCanvasOf(main) is { } c) c.Fov = 60;
            });
            await Shot(main, "03_himlen_hela", () =>
            {
                main.ShowSkyAt(Local(2027, 8, 15, 23), null);
                if (SkyCanvasOf(main) is { } c) { c.ViewAlt = 35; c.Fov = 170; }
            });
            var m31 = DeepSky.All.FirstOrDefault(d => d.M == 31);
            await Shot(main, "04_himlen_andromeda", () =>
            {
                main.ShowSkyAt(Local(2027, 10, 15, 22), m31 is null ? null : new SkySelection(Dso: m31));
                if (SkyCanvasOf(main) is { } c) c.Fov = 12;
            });
            var m42 = DeepSky.All.FirstOrDefault(d => d.M == 42);
            await Shot(main, "05_himlen_orionnebulosan", () =>
            {
                main.ShowSkyAt(Local(2027, 1, 15, 22), m42 is null ? null : new SkySelection(Dso: m42));
                if (SkyCanvasOf(main) is { } c) c.Fov = 8;
            });

            await Shot(main, "05b_himlen_jupiter", () =>
            {
                main.ShowSkyAt(Local(2027, 1, 15, 23), new SkySelection(Body: SolarSystem.Jupiter));
                if (SkyCanvasOf(main) is { } c) c.Fov = 1.0;
            });
            // --- Genom kikare och teleskop
            Instrument? Inst(string start) => Instrument.All.FirstOrDefault(i => i is not null && i.Name.StartsWith(start, StringComparison.Ordinal));
            async Task Scope(string name, DateTime utc, SkySelection sel, Instrument? inst)
            {
                await Shot(main, name, () =>
                {
                    main.ShowSkyAt(utc, sel);
                    if (SkyCanvasOf(main) is { } c && inst is not null) { c.Eyepiece = inst; c.Fov = c.EyepieceFov(inst); }
                });
            }
            await Scope("05c_teleskop_jupiter", Local(2027, 1, 15, 23), new SkySelection(Body: SolarSystem.Jupiter), Inst("Teleskop 200 mm, 10"));
            await Scope("05d_teleskop_saturnus", Local(2026, 11, 15, 19), new SkySelection(Body: SolarSystem.Saturn), Inst("Teleskop 200 mm, 10"));
            await Scope("05e_teleskop_manen", Local(2026, 11, 26, 18), new SkySelection(Body: SolarSystem.Moon), Inst("Teleskop 114"));
            var m45 = DeepSky.All.FirstOrDefault(d => d.M == 45);
            if (m45 is not null) await Scope("05f_kikare_plejaderna", Local(2026, 12, 1, 22), new SkySelection(Dso: m45), Inst("Kikare 10"));
            await Scope("05g_teleskop_dagtid", Local(2026, 11, 15, 8), new SkySelection(Body: SolarSystem.Jupiter), Inst("Teleskop 114"));
            if (SkyCanvasOf(main) is { } sc) sc.Eyepiece = null;

            await Shot(main, "06_tur_stjarnas_liv", () => main.StartTour(Tours.All[0]));
            await Shot(main, "07_tour_ui", () => main.ShowView("Tours"));

            // --- Övriga sidor
            foreach (var (key, name) in new[]
                     {
                         ("Events", "10_handelser"), ("Sats", "11_satelliter"), ("Small", "11b_kometer"), ("Tonight", "09_i_kvall"), ("Solar", "12_solsystemet"), ("Stars", "13_stjarnors_liv"),
                         ("Exo", "14_exoplaneter"), ("Cosmos", "15_kosmologi"), ("Lab", "16_fysiklabb"), ("Quiz", "17_quiz"),
                         ("Chart", "18_stjarnkarta"), ("About", "19_om"),
                     })
                await Shot(main, name, () => main.ShowView(key), key is "Sats" or "Events" or "Small" or "Tonight" ? 12000 : 2500);

            // --- Solsystemet 3D på nära håll
            foreach (var (body, name) in new[] { (SolarSystem.Saturn, "20_solsystemet_saturnus"), (SolarSystem.Jupiter, "21_solsystemet_jupiter") })
                await Shot(main, name, () =>
                {
                    main.ShowView("Solar");
                    if (main.CurrentView is SolarSystemView v) v.Scene.FocusOn(body);
                }, 5000);

            // --- Flyg dit
            var bodies = SolarSystem.Compute(new SkyFrame(DateTime.UtcNow, 59.33, 18.07).T);
            async Task Fly(string name, SkySelection sel, double yaw = 0, double pitch = 0, double dist = 1, double u = 1)
            {
                try
                {
                    var t = Journey.Create(sel, bodies, null);
                    if (t is null) { LogText.AppendLine($"{name}: inget resmål"); return; }
                    var canvas = new FlyCanvas();
                    var w = new Window
                    {
                        Width = 1600, Height = 900, Left = 0, Top = 0, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                        WindowStartupLocation = WindowStartupLocation.Manual, Background = Brushes.Black, Content = canvas, ShowInTaskbar = false,
                    };
                    w.Show();
                    canvas.Setup(t, bodies);
                    canvas.JumpTo(u, yaw, pitch, dist);
                    await Wait(1200);
                    Save(canvas, name);
                    w.Close();
                }
                catch (Exception ex) { LogText.AppendLine($"{name}: FEL {ex}"); }
            }
            await Fly("30_flyg_jupiter", new SkySelection(Body: SolarSystem.Jupiter));
            await Fly("31_flyg_saturnus", new SkySelection(Body: SolarSystem.Saturn));
            await Fly("32_flyg_saturnus_snett", new SkySelection(Body: SolarSystem.Saturn), yaw: 2.4, pitch: 0.45);
            await Fly("33_flyg_mars", new SkySelection(Body: SolarSystem.Mars));
            await Fly("34_flyg_manen", new SkySelection(Body: SolarSystem.Moon));
            await Fly("35_flyg_venus", new SkySelection(Body: SolarSystem.Venus));
            await Fly("36_flyg_solen", new SkySelection(Body: SolarSystem.Sun));
            if (star("Betelgeuse") is { } bet) await Fly("37_flyg_betelgeuse", new SkySelection(Star: bet));
            if (star("Vega") is { } vega) await Fly("38_flyg_vega", new SkySelection(Star: vega));
            if (star("Rigel") is { } rigel) await Fly("39_flyg_rigel", new SkySelection(Star: rigel));
            if (m31 is not null) await Fly("40_flyg_andromeda", new SkySelection(Dso: m31));
            if (m42 is not null) await Fly("41_flyg_orionnebulosan", new SkySelection(Dso: m42));
            if (DeepSky.All.FirstOrDefault(d => d.M == 13) is { } m13) await Fly("42_flyg_m13", new SkySelection(Dso: m13));
            if (star("Sirius") is { } sir) await Fly("43_flyg_halvvags_sirius", new SkySelection(Star: sir), u: 0.5);

            // Exoplanetsystem
            foreach (var exoStar in new[] { "TRAPPIST-1", "Kepler-90" })
                if (ExoplanetCatalog.All.FirstOrDefault(x => x.Star == exoStar) is { } ep && Journey.ForExoSystem(ep) is { } et)
                {
                    try
                    {
                        var canvas = new FlyCanvas();
                        var w = new Window { Width = 1600, Height = 900, Left = 0, Top = 0, WindowStyle = WindowStyle.None, WindowStartupLocation = WindowStartupLocation.Manual, Background = Brushes.Black, Content = canvas, ShowInTaskbar = false };
                        w.Show();
                        canvas.Setup(et, bodies);
                        canvas.JumpTo(1);
                        await Wait(1500);
                        Save(canvas, "47_flyg_" + exoStar.ToLowerInvariant());
                        w.Close();
                    }
                    catch (Exception ex) { LogText.AppendLine($"{exoStar}: FEL {ex}"); }
                }
                else LogText.AppendLine($"{exoStar}: saknas i katalogen");

            // Småkroppar (hämtas från JPL/MPC)
            await Services.SmallBodyService.Instance.EnsureLoadedAsync();
            var smalls = Services.SmallBodyService.Instance;
            LogText.AppendLine(smalls.Status);
            if (smalls.Dwarfs.FirstOrDefault(b => b.Name == "Pluto") is { } pluto) await Fly("44_flyg_pluto", new SkySelection(Small: pluto));
            if (smalls.Dwarfs.FirstOrDefault(b => b.Name == "Ceres") is { } ceres) await Fly("45_flyg_ceres", new SkySelection(Small: ceres));
            var f0 = new SkyFrame(DateTime.UtcNow, 59.33, 18.07);
            if (smalls.Comets.Select(c => c.State(f0)).Where(s => !double.IsNaN(s.Magnitude)).OrderBy(s => s.Magnitude).FirstOrDefault() is { } bright)
            {
                LogText.AppendLine($"Ljusaste kometen: {bright.Body.Name} mag {bright.Magnitude:0.0}, r {bright.SunDistance:0.00}, Δ {bright.EarthDistance:0.00}");
                await Fly("46_flyg_komet", new SkySelection(Small: bright.Body));
            }
            if (smalls.Dwarfs.FirstOrDefault(b => b.Name == "Ceres") is { } c2)
            {
                var s2 = c2.State(f0);
                LogText.AppendLine($"Ceres: mag {s2.Magnitude:0.0}, r {s2.SunDistance:0.000}, Δ {s2.EarthDistance:0.000}, RA/Dek {Math.Atan2(s2.Dir.Y, s2.Dir.X) * 180 / Math.PI / 15:0.000} h / {Math.Asin(s2.Dir.Z) * 180 / Math.PI:0.00}°");
            }

            LogText.AppendLine("Klart.");
        }
        catch (Exception ex)
        {
            LogText.AppendLine("FEL: " + ex);
        }
        File.WriteAllText(Path.Combine(dir, "logg.txt"), LogText.ToString());
        Application.Current.Shutdown();
    }

    private static SkyCanvas? SkyCanvasOf(MainWindow main) => main.CurrentView is SkyView v ? v.Sky : null;

    private static async Task Shot(MainWindow main, string name, Action setup, int waitMs = 2500)
    {
        try
        {
            setup();
            await Wait(waitMs);
            Save((FrameworkElement)main.Content, name);
        }
        catch (Exception ex)
        {
            LogText.AppendLine($"{name}: FEL {ex}");
        }
    }

    private static async Task Wait(int ms)
    {
        await Task.Delay(ms);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private static void Save(FrameworkElement e, string name)
    {
        int w = (int)Math.Max(1, e.ActualWidth), h = (int)Math.Max(1, e.ActualHeight);
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new VisualBrush(e), null, new Rect(0, 0, w, h));
        }
        bmp.Render(dv);
        var enc = new JpegBitmapEncoder { QualityLevel = 88 };
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(Path.Combine(_dir, name + ".jpg"));
        enc.Save(fs);
        LogText.AppendLine($"{name}: {w}×{h}");
    }
}
