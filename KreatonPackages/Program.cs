using Velopack;

namespace KreatonPackages;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Must be the first thing to run: handles Velopack's install/update/uninstall hooks
        // and may exit the process. Don't swallow exceptions here.
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();

        // A new version that finished downloading while the app ran is installed now that it has closed.
        BackgroundUpdate.ApplyOnExit();
    }
}
