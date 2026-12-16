using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace KreatonPackages;

/// <summary>Version, links, licence and the manual update check.</summary>
public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = BuildInfo.Display + " · .NET " + Environment.Version.ToString(2) + " · " + BuildInfo.Copyright;
        RepoLink.NavigateUri = new Uri(BuildInfo.RepoUrl);
        StoreLink.NavigateUri = new Uri(AppSettings.DefaultCatalogUrl);
        LicenseLink.NavigateUri = new Uri(BuildInfo.RepoUrl + "/blob/main/LICENSE");
        NoticesLink.NavigateUri = new Uri(BuildInfo.RepoUrl + "/blob/main/THIRD-PARTY-NOTICES.md");
    }

    void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    void Coffee_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(BuildInfo.BuyMeACoffeeUrl) { UseShellExecute = true });

    async void CheckForUpdates_Click(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        try { await BackgroundUpdate.CheckNowAsync(this); }
        finally { UpdateButton.IsEnabled = true; }
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}
