using System.Windows;
using Velopack;
using Velopack.Sources;

namespace KreatonPackages;

/// <summary>
/// Checks GitHub for a newer release of this app when it starts and downloads it in the background,
/// then installs it after the app has closed, so the next start runs the new version.
/// Check for updates in About still updates right away.
/// </summary>
internal static class BackgroundUpdate
{
    private static UpdateManager? _manager;
    private static Task<UpdateInfo?>? _download;

    public static UpdateManager CreateManager() =>
        new(new GithubSource(BuildInfo.RepoUrl, accessToken: null, prerelease: false));

    /// <summary>Starts the check and download without waiting. Call after VelopackApp.Build().Run().</summary>
    public static void Start()
    {
        var manager = CreateManager();
        if (!manager.IsInstalled)
            return; // run from Visual Studio or a build folder: nothing to update

        _manager = manager;
        _download = Task.Run(async () =>
        {
            try
            {
                var update = await manager.CheckForUpdatesAsync();
                if (update is not null)
                    await manager.DownloadUpdatesAsync(update);
                return update;
            }
            catch
            {
                return null; // offline or GitHub unreachable: try again next start
            }
        });
    }

    /// <summary>
    /// Call when the app has closed. If a download finished, hands it to Velopack's updater, which waits
    /// for this process to exit and installs it silently without restarting the app.
    /// Returns true if the updater was started.
    /// </summary>
    public static bool ApplyOnExit()
    {
        if (_manager is null || _download is not { IsCompletedSuccessfully: true, Result: { } update })
            return false;

        try
        {
            _manager.WaitExitThenApplyUpdates(update.TargetFullRelease, silent: true, restart: false);
            return true;
        }
        catch
        {
            return false; // never stop the app from closing over an update
        }
    }

    /// <summary>Check now and, if the user agrees, install and restart. For About and the app's own card.</summary>
    public static async Task CheckNowAsync(Window owner)
    {
        const string title = "Check for updates";
        var manager = CreateManager();
        if (!manager.IsInstalled)
        {
            MessageBox.Show(owner, "Updates work in the installed app, not in a development build.", title);
            return;
        }
        try
        {
            var update = await manager.CheckForUpdatesAsync();
            if (update is null)
            {
                MessageBox.Show(owner, "You have the latest version.", title);
                return;
            }
            if (MessageBox.Show(owner, $"Version {update.TargetFullRelease.Version} is available. Download and install it now?", title,
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            await manager.DownloadUpdatesAsync(update);
            manager.ApplyUpdatesAndRestart(update);
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, $"The update check failed: {ex.Message}", title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
