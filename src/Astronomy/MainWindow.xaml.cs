using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Astronomy.Infrastructure;
using Astronomy.Views;

namespace Astronomy;

public partial class MainWindow : Window
{
    public static MainWindow Instance { get; private set; } = null!;

    /// <summary>COLORREF (0x00BBGGRR) för titelraden = #0B1020, samma som bakgrunden.</summary>
    private const int CaptionColor = 0x0020100B;

    private readonly Dictionary<string, FrameworkElement> _views = [];

    public MainWindow()
    {
        Instance = this;
        InitializeComponent();

        Title = $"{AppInfo.Name} {AppInfo.DisplayVersion}";
        VersionBadge.Text = AppInfo.DisplayVersion;
        VersionText.Text = AppInfo.Version;
        BuildText.Text = $"Byggd {AppInfo.BuildDate:yyyy-MM-dd}";

        SourceInitialized += (_, _) =>
        {
            // Anpassa storleken till skärmen och centrera – titelraden ska aldrig hamna utanför.
            Native.FitAndCenter(this, 1440, 900);
            Native.UseDarkTitleBar(this, CaptionColor);
            TaskbarIcon.Apply(this);
        };
        // Sätt ikonen en gång till när fönstret visas, ifall WPF har skrivit över den.
        Loaded += (_, _) => TaskbarIcon.Apply(this);
        Closing += (_, _) =>
        {
            if (_views.TryGetValue("Sky", out var v) && v is SkyView sky) sky.SaveState();
        };

        Navigate("Sky");
        Log.Info("Astronomy startade");
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        // Checked kan avfyras under InitializeComponent innan Host finns.
        if (Host is null) return;
        if (sender is RadioButton { Tag: string key }) Navigate(key);
    }

    /// <summary>Byter till himlen och visar en viss tid och ett visst objekt (används av Händelser).</summary>
    public void ShowSkyAt(DateTime utc, Astro.SkySelection? target)
    {
        NavSky.IsChecked = true;
        Navigate("Sky");
        if (_views.TryGetValue("Sky", out var v) && v is SkyView sky) sky.GoTo(utc, target);
    }

    private void VersionCard_Click(object sender, MouseButtonEventArgs e) => NavAbout.IsChecked = true;

    private void Navigate(string key)
    {
        if (!_views.TryGetValue(key, out var view))
        {
            view = key switch
            {
                "Sky" => new SkyView(),
                "Events" => new EventsView(),
                "Sats" => new SatellitesView(),
                "Solar" => new SolarSystemView(),
                "Stars" => new StarsView(),
                "Exo" => new ExoplanetsView(),
                "Cosmos" => new CosmosView(),
                "Quiz" => new QuizView(),
                "Lab" => new LabView(),
                "Chart" => new StarChartView(),
                "About" => new AboutView(),
                _ => throw new ArgumentOutOfRangeException(nameof(key)),
            };
            _views[key] = view;
        }
        Host.Content = view;
    }
}
