using System.Text.Json;

namespace KreatonPackages;

public sealed class AppSettings
{
    public const string DefaultManifestUrl = "https://raw.githubusercontent.com/kreaton/WindowsApps/main/packages.json";
    public const string DefaultCatalogUrl = "https://kreaton.github.io/WindowsApps/";

    /// <summary>Where packages.json lives; a GitHub Action rebuilds it four times a day.</summary>
    public string ManifestUrl { get; set; } = DefaultManifestUrl;
    /// <summary>The store web page whose app cards (icons, taglines, colours) the app shows.</summary>
    public string CatalogUrl { get; set; } = DefaultCatalogUrl;
    public bool ShowAll { get; set; }
    /// <summary>The card order: Store, Name, Newest or State.</summary>
    public string SortBy { get; set; } = "Store";

    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KreatonPackages");

    static string FilePath => Path.Combine(DataDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
                if (string.IsNullOrWhiteSpace(s.ManifestUrl)) s.ManifestUrl = DefaultManifestUrl;
                if (string.IsNullOrWhiteSpace(s.CatalogUrl)) s.CatalogUrl = DefaultCatalogUrl;
                return s;
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
