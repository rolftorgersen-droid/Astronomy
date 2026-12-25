using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Astronomy.Infrastructure;
using Astronomy.Services;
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
        Loaded += (_, _) =>
        {
            TaskbarIcon.Apply(this);
            Astronomy.Controls.Display.Scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        };
        // Flyttas fönstret till en skärm med annan skalning ritas bilderna om i rätt upplösning.
        DpiChanged += (_, e) => Astronomy.Controls.Display.Scale = e.NewDpi.PixelsPerDip;
        Closing += (_, _) =>
        {
            if (_views.TryGetValue("Sky", out var v) && v is SkyView sky) sky.SaveState();
            SkyScreens.CloseAll();
        };

        SizeChanged += (_, e) => SetCompactMenu(e.NewSize.Width < CompactMenuWidth);

        Navigate("Sky");
        Log.Info("Astronomy startade");
        if (!App.ScreenshotMode) StartUpdateChecks();
    }

    /// <summary>I fönster smalare än så visar menyn bara ikoner, så att innehållet får plats.</summary>
    private const double CompactMenuWidth = 1280;
    private bool _compactMenu;

    private void SetCompactMenu(bool compact)
    {
        if (compact == _compactMenu) return;
        _compactMenu = compact;

        var text = compact ? Visibility.Collapsed : Visibility.Visible;
        SidebarColumn.Width = new GridLength(compact ? 80 : 276);
        SidebarPanel.Margin = compact ? new Thickness(8, 18, 8, 14) : new Thickness(14, 18, 14, 14);
        LogoText.Visibility = text;
        VersionCard.Visibility = text;

        foreach (var child in NavPanel.Children)
        {
            if (child is TextBlock heading)
            {
                heading.Visibility = text;
            }
            else if (child is RadioButton { Content: StackPanel { Children: [TextBlock icon, TextBlock label] } } button)
            {
                icon.Margin = new Thickness(0, 0, compact ? 0 : 12, 0);
                label.Visibility = text;
                button.ToolTip = compact ? label.Text : null;
            }
        }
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

    /// <summary>Startar en guidad tur på himlen.</summary>
    public void StartTour(Astro.Tour tour)
    {
        NavSky.IsChecked = true;
        Navigate("Sky");
        if (_views.TryGetValue("Sky", out var v) && v is SkyView sky) sky.StartTour(tour);
    }

    /// <summary>Visar en sida (används av skärmbildsläget).</summary>
    public void ShowView(string key)
    {
        foreach (var button in NavPanel.Children.OfType<RadioButton>())
            if (button.Tag is string tag && tag == key) button.IsChecked = true;
        Navigate(key);
    }

    public object? CurrentView => Host.Content;

    private void VersionCard_Click(object sender, MouseButtonEventArgs e) => NavAbout.IsChecked = true;

    private void Navigate(string key)
    {
        if (!_views.TryGetValue(key, out var view))
        {
            view = key switch
            {
                "Sky" => new SkyView(),
                "Events" => new EventsView(),
                "Tonight" => new TonightView(),
                "Sats" => new SatellitesView(),
                "Solar" => new SolarSystemView(),
                "Small" => new SmallBodiesView(),
                "Stars" => new StarsView(),
                "Exo" => new ExoplanetsView(),
                "Cosmos" => new CosmosView(),
                "Quiz" => new QuizView(),
                "Tours" => new ToursView(),
                "Lab" => new LabView(),
                "Chart" => new StarChartView(),
                "About" => new AboutView(),
                _ => throw new ArgumentOutOfRangeException(nameof(key)),
            };
            _views[key] = view;
            Responsive.Attach(view);
        }
        Host.Content = view;
    }

    // ------------------------------------------------------- Uppdateringar

    private readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(12) };
    private UpdateInfo? _update;
    private bool _installing;

    private void StartUpdateChecks()
    {
        Updater.RemoveDownloads();
        _updateTimer.Tick += (_, _) => _ = CheckForUpdateAsync(manual: false);
        _updateTimer.Start();
        // Lite efter starten, så att programmet hinner bli klart först.
        var first = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        first.Tick += (_, _) =>
        {
            first.Stop();
            _ = CheckForUpdateAsync(manual: false);
        };
        first.Start();
    }

    /// <summary>
    /// Letar efter en ny version. Automatiskt: tyst om inget hittas eller något går fel, och visar bara
    /// en rad överst i fönstret. Manuellt: returnerar ett svar att visa.
    /// </summary>
    public async Task<string> CheckForUpdateAsync(bool manual)
    {
        var settings = AppSettings.Current;
        if (!manual && !settings.CheckForUpdates) return "";
        if (_installing) return "En uppdatering installeras redan.";
        try
        {
            var info = await Updater.CheckAsync();
            if (info is null) return $"Du har den senaste versionen ({AppInfo.Version}).";
            if (!manual && info.Version == settings.SkippedVersion) return "";
            _update = info;
            UpdateHeading.Text = $"Ny version av Astronomy: {info.Version}  (du har {AppInfo.Version})";
            var firstLine = info.Notes.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault(l => !l.StartsWith('#')) ?? "";
            UpdateText.Text = firstLine.Length > 0
                ? firstLine.TrimStart('-', ' ').Replace("**", "")
                : "Installeras på någon minut. Inställningar finns kvar.";
            UpdateButtons.IsEnabled = true;
            UpdateProgress.Visibility = Visibility.Collapsed;
            UpdateBar.Visibility = Visibility.Visible;
            return $"Version {info.Version} finns. Klicka på Installera nu överst i fönstret.";
        }
        catch (Exception ex)
        {
            if (manual) Log.Error("Sökning efter uppdatering misslyckades", ex);
            return "Det gick inte att leta efter uppdateringar just nu.\n" + ex.Message;
        }
    }

    private async void UpdateInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_update is not { } info || _installing) return;
        _installing = true;
        UpdateButtons.IsEnabled = false;
        UpdateProgress.Value = 0;
        UpdateProgress.Visibility = Visibility.Visible;
        UpdateText.Text = $"Laddar ner Astronomy {info.Version} …";
        try
        {
            var file = await Updater.DownloadAsync(info, new Progress<(double Fraction, string Text)>(p =>
            {
                UpdateProgress.Value = p.Fraction;
                UpdateText.Text = p.Text;
            }), CancellationToken.None);

            UpdateText.Text = "Installerar … programmet startar igen om en stund.";
            Log.Info($"Installerar version {info.Version}");
            await Task.Delay(400);
            Updater.InstallAndExit(file);
        }
        catch (Exception ex)
        {
            _installing = false;
            UpdateButtons.IsEnabled = true;
            UpdateProgress.Visibility = Visibility.Collapsed;
            UpdateText.Text = "Uppdateringen misslyckades.";
            Log.Error("Uppdateringen misslyckades", ex);
            MessageBox.Show(this, "Uppdateringen kunde inte laddas ner eller installeras.\n\n" + ex.Message, AppInfo.Name,
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateNotes_Click(object sender, RoutedEventArgs e) =>
        Native.Open(_update?.PageUrl is { Length: > 0 } url ? url : AppInfo.DownloadPage);

    private void UpdateLater_Click(object sender, RoutedEventArgs e) => UpdateBar.Visibility = Visibility.Collapsed;

    private void UpdateSkip_Click(object sender, RoutedEventArgs e)
    {
        if (_update is not null)
        {
            AppSettings.Current.SkippedVersion = _update.Version;
            AppSettings.Current.Save();
        }
        UpdateBar.Visibility = Visibility.Collapsed;
    }
}
