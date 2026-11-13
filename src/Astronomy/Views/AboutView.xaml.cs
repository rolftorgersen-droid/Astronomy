using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using Astronomy.Infrastructure;
using Astronomy.Services;

namespace Astronomy.Views;

public partial class AboutView : UserControl
{
    private bool _loading = true;

    public AboutView()
    {
        InitializeComponent();
        VersionText.Text = $"Version {AppInfo.Version}";
        BuildText.Text = $"Byggd {AppInfo.BuildDate:yyyy-MM-dd HH:mm}";
        DescriptionText.Text = AppInfo.Description;
        RuntimeText.Text = $"Körs på {AppInfo.Runtime}";
        CopyrightText.Text = AppInfo.Copyright;
        AutoUpdateCheck.IsChecked = AppSettings.Current.CheckForUpdates;
        _loading = false;
    }

    private void AutoUpdate_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppSettings.Current.CheckForUpdates = AutoUpdateCheck.IsChecked == true;
        AppSettings.Current.Save();
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e)
    {
        CheckNowButton.IsEnabled = false;
        UpdateStatus.Visibility = Visibility.Visible;
        UpdateStatus.Text = "Letar efter en ny version …";
        try
        {
            UpdateStatus.Text = await MainWindow.Instance.CheckForUpdateAsync(manual: true);
        }
        finally
        {
            CheckNowButton.IsEnabled = true;
        }
    }

    private void DownloadPage_Click(object sender, RoutedEventArgs e) => Native.Open(AppInfo.DownloadPage);

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e) => Native.Open(AppInfo.DataFolder);

    private void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Native.Open(e.Uri.AbsoluteUri);
        e.Handled = true;
    }
}
