using System.Windows;

namespace KreatonPackages;

public partial class SettingsWindow : Window
{
    readonly AppSettings _settings;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        UrlBox.Text = settings.ManifestUrl;
        CatalogBox.Text = settings.CatalogUrl;
        ShowAllBox.IsChecked = settings.ShowAll;
    }

    void Reset_Click(object sender, RoutedEventArgs e)
    {
        UrlBox.Text = AppSettings.DefaultManifestUrl;
        CatalogBox.Text = AppSettings.DefaultCatalogUrl;
    }

    static bool IsWebAddress(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp);

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var url = UrlBox.Text.Trim();
        var catalog = CatalogBox.Text.Trim();
        if (!IsWebAddress(url) || !IsWebAddress(catalog))
        {
            MessageBox.Show(this, "Enter full http(s) addresses for the store page and packages.json.");
            return;
        }
        _settings.ManifestUrl = url;
        _settings.CatalogUrl = catalog;
        _settings.ShowAll = ShowAllBox.IsChecked == true;
        _settings.Save();
        DialogResult = true;
    }
}
