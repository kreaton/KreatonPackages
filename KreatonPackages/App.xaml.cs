using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace KreatonPackages;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(e.Exception.Message, "Kreaton Packages", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ApplyStoreColors();
        Updater.Start(BuildInfo.RepoUrl);
        SystemEvents.UserPreferenceChanged += (_, args) =>
        {
            if (args.Category == UserPreferenceCategory.General) Dispatcher.Invoke(ApplyStoreColors);
        };
    }

    /// <summary>The page's dark colours when Windows apps are set to dark, like the page's prefers-color-scheme.</summary>
    void ApplyStoreColors()
    {
        bool dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is int light && light == 0;
        void Set(string key, string lightColor, string darkColor)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? darkColor : lightColor));
            b.Freeze();
            Resources[key] = b;
        }
        Set("StoreBg", "#FFF8EE", "#1C1A26");
        Set("StoreDots", "#F3E3C9", "#2A2738");
        Set("StoreSurface", "#FFFFFF", "#262334");
        Set("StoreInk", "#2B2340", "#F4EFE6");
        Set("StoreInkSoft", "#625A78", "#B6AEC8");
        Set("StoreLine", "#EADFCD", "#3A3550");
        Set("StoreTagBg", "#F6EFE3", "#322E44");
        Resources["StoreShadowColor"] = (Color)ColorConverter.ConvertFromString(dark ? "#000000" : "#2B2340");
    }
}
