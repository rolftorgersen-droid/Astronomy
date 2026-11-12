using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using Astronomy.Infrastructure;

namespace Astronomy.Views;

public partial class AboutView : UserControl
{
    public AboutView()
    {
        InitializeComponent();
        VersionText.Text = $"Version {AppInfo.Version}";
        BuildText.Text = $"Byggd {AppInfo.BuildDate:yyyy-MM-dd HH:mm}";
        DescriptionText.Text = AppInfo.Description;
        RuntimeText.Text = $"Körs på {AppInfo.Runtime}";
        CopyrightText.Text = AppInfo.Copyright;
    }

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e) => Native.Open(AppInfo.DataFolder);

    private void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Native.Open(e.Uri.AbsoluteUri);
        e.Handled = true;
    }
}
