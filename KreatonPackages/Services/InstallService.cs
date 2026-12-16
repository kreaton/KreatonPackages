using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

namespace KreatonPackages;

/// <summary>
/// Downloads release assets straight from GitHub (so the browser, and Edge's "Keep" prompts, are never involved)
/// and installs / updates / uninstalls them using the package's own installer. No external tools are used.
/// </summary>
public sealed class InstallService : IDisposable
{
    readonly HttpClient _http = new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.None,
        AllowAutoRedirect = true,
    }) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>Asks the user a yes/no question (used before closing a running app).</summary>
    public Func<string, Task<bool>> Confirm { get; set; } = _ => Task.FromResult(true);

    public InstallService()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KreatonPackages/1.0");
    }

    // ------------------------------------------------------------------ install / update

    public async Task InstallAsync(PackageItem p, CancellationToken ct = default)
    {
        var asset = p.Asset ?? throw new InvalidOperationException("No installable asset in the latest release.");
        var tempDir = Path.Combine(Path.GetTempPath(), "KreatonPackages", p.Repo);
        Directory.CreateDirectory(tempDir);
        var file = Path.Combine(tempDir, asset.Name);

        try
        {
            p.SetBusy("Downloading…", indeterminate: false);
            await DownloadAsync(asset, file, v => p.Progress = v, ct).ConfigureAwait(true);

            var existing = p.Installed;
            var running = new List<Process>();
            string? relaunch = null;

            if (existing?.Dir != null)
            {
                running = FindRunning(existing.Dir);
                if (running.Count > 0)
                {
                    if (!await Confirm($"{p.Repo} is running and must be closed to update it. Close it now?").ConfigureAwait(true))
                        throw new OperationCanceledException();
                    p.SetBusyText("Closing running app…", true);
                    await CloseAsync(running).ConfigureAwait(true);
                    if (existing.Kind == InstallKind.Velopack) relaunch = existing.UpdateExe;
                }
            }

            p.SetBusyText("Installing…", true);
            switch (p.Kind)
            {
                case PackageKind.VelopackSetup:
                    await RunChecked(file, "--silent", false, "Setup", ct).ConfigureAwait(true);
                    break;

                case PackageKind.Msi:
                    await RunChecked("msiexec.exe", $"/i \"{file}\" /qn /norestart", true, "Windows Installer", ct).ConfigureAwait(true);
                    break;

                case PackageKind.GenericExe:
                    // Unknown installer: we can't know its silent switch, so let it show its own UI.
                    await RunChecked(file, "", false, "Installer", ct, showUi: true).ConfigureAwait(true);
                    break;

                case PackageKind.Portable:
                    await InstallPortable(p, file, ct).ConfigureAwait(true);
                    break;

                default:
                    throw new InvalidOperationException("Unsupported package type.");
            }

            if (relaunch != null && File.Exists(relaunch))
            {
                try { Process.Start(new ProcessStartInfo(relaunch, "start") { WorkingDirectory = Path.GetDirectoryName(relaunch)!, UseShellExecute = false }); }
                catch { }
            }
        }
        finally
        {
            TryDelete(file);
            try { if (!Directory.EnumerateFileSystemEntries(tempDir).Any()) Directory.Delete(tempDir); } catch { }
        }
    }

    async Task InstallPortable(PackageItem p, string zip, CancellationToken ct)
    {
        var dest = Path.Combine(InstalledApps.PortableRoot, p.PackId);
        var staging = dest + ".new";
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
        Directory.CreateDirectory(InstalledApps.PortableRoot);

        await Task.Run(() => ZipFile.ExtractToDirectory(zip, staging, true), ct).ConfigureAwait(true);

        if (Directory.Exists(dest)) Directory.Delete(dest, true);
        Directory.Move(staging, dest);
        File.WriteAllText(Path.Combine(dest, ".version"), VersionUtil.Clean(p.Release?.Tag));
    }

    // ------------------------------------------------------------------ uninstall

    public async Task UninstallAsync(PackageItem p, CancellationToken ct = default)
    {
        var inst = p.Installed ?? throw new InvalidOperationException("Not installed.");
        p.SetBusy("Uninstalling…", true);

        if (inst.Dir != null)
        {
            var running = FindRunning(inst.Dir);
            if (running.Count > 0)
            {
                if (!await Confirm($"{p.Repo} is running and must be closed to uninstall it. Close it now?").ConfigureAwait(true))
                    throw new OperationCanceledException();
                await CloseAsync(running).ConfigureAwait(true);
            }
        }

        switch (inst.Kind)
        {
            case InstallKind.Velopack:
                {
                    int code = await RunAsync(inst.UpdateExe!, "uninstall --silent", false, false, ct).ConfigureAwait(true);
                    if (code != 0)   // older Velopack/Squirrel style
                        code = await RunAsync(inst.UpdateExe!, "--uninstall --silent", false, false, ct).ConfigureAwait(true);
                    if (code != 0) throw new InvalidOperationException($"The uninstaller exited with code {code}.");

                    // Update.exe removes its own folder a moment after it exits – wait for that.
                    for (int i = 0; i < 40 && File.Exists(inst.UpdateExe); i++)
                        await Task.Delay(250, ct).ConfigureAwait(true);
                    break;
                }

            case InstallKind.Portable:
                await Task.Run(() => Directory.Delete(inst.Dir!, true), ct).ConfigureAwait(true);
                break;

            case InstallKind.Registry:
                {
                    int code;
                    if (inst.IsMsi && inst.KeyName != null && inst.KeyName.StartsWith('{'))
                        code = await RunAsync("msiexec.exe", $"/x {inst.KeyName} /qn /norestart", true, false, ct).ConfigureAwait(true);
                    else if (!string.IsNullOrWhiteSpace(inst.QuietUninstallString))
                        code = await RunCommandLineAsync(inst.QuietUninstallString!, false, ct).ConfigureAwait(true);
                    else if (!string.IsNullOrWhiteSpace(inst.UninstallString))
                        code = await RunCommandLineAsync(inst.UninstallString!, true, ct).ConfigureAwait(true);
                    else
                        throw new InvalidOperationException("This program did not register an uninstall command.");
                    if (code != 0 && code != 3010) throw new InvalidOperationException($"The uninstaller exited with code {code}.");
                    break;
                }
        }
    }

    // ------------------------------------------------------------------ launch

    public void Launch(PackageItem p)
    {
        var inst = p.Installed;
        if (inst == null) return;

        if (inst.Kind == InstallKind.Velopack && inst.UpdateExe != null)
        {
            Process.Start(new ProcessStartInfo(inst.UpdateExe, "start")
            {
                WorkingDirectory = inst.Dir!, UseShellExecute = false
            });
        }
        else if (inst.Kind == InstallKind.Portable && inst.Dir != null)
        {
            var exe = Directory.EnumerateFiles(inst.Dir, "*.exe", SearchOption.TopDirectoryOnly)
                           .FirstOrDefault(f => !Path.GetFileName(f).Equals("Update.exe", StringComparison.OrdinalIgnoreCase))
                      ?? Directory.EnumerateFiles(inst.Dir, "*.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (exe == null) throw new FileNotFoundException("No executable found in the portable folder.");
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = true });
        }
        else if (inst.LaunchExe != null)
        {
            Process.Start(new ProcessStartInfo(inst.LaunchExe) { WorkingDirectory = Path.GetDirectoryName(inst.LaunchExe)!, UseShellExecute = true });
        }
    }

    // ------------------------------------------------------------------ helpers

    async Task DownloadAsync(ReleaseAsset asset, string dest, Action<double> progress, CancellationToken ct)
    {
        using var resp = await _http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(true);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? asset.Size;

        await using (var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(true))
        await using (var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            var buf = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(true)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(true);
                done += n;
                if (total > 0) progress(done * 100.0 / total);
            }
        }

        if (asset.Size > 0 && new FileInfo(dest).Length != asset.Size)
            throw new IOException("Download was incomplete – please try again.");

        // GitHub publishes a SHA-256 digest for each asset; verify it when present.
        if (asset.Digest is { } d && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            await using var fs = File.OpenRead(dest);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(true));
            if (!hash.Equals(d[7..], StringComparison.OrdinalIgnoreCase))
                throw new IOException("Downloaded file does not match GitHub's checksum – aborting.");
        }
    }

    static async Task RunChecked(string file, string args, bool elevate, string what, CancellationToken ct, bool showUi = false)
    {
        int code = await RunAsync(file, args, elevate, showUi, ct).ConfigureAwait(true);
        if (code != 0 && code != 3010)
            throw new InvalidOperationException($"{what} exited with code {code}.");
    }

    static async Task<int> RunAsync(string file, string args, bool elevate, bool showUi, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            UseShellExecute = elevate || showUi,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(file) is { Length: > 0 } wd && Directory.Exists(wd) ? wd : Environment.CurrentDirectory,
        };
        if (elevate) psi.Verb = "runas";

        try
        {
            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Could not start " + file);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(15));
            await proc.WaitForExitAsync(timeout.Token).ConfigureAwait(true);
            return proc.ExitCode;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException("Administrator permission was declined.");
        }
    }

    /// <summary>Runs a registry "UninstallString" such as: "C:\x\unins000.exe" /SILENT</summary>
    static async Task<int> RunCommandLineAsync(string commandLine, bool showUi, CancellationToken ct)
    {
        commandLine = commandLine.Trim();
        string file, args;
        if (commandLine.StartsWith('"'))
        {
            int end = commandLine.IndexOf('"', 1);
            file = commandLine[1..end];
            args = commandLine[(end + 1)..].Trim();
        }
        else
        {
            int sp = commandLine.IndexOf(' ');
            (file, args) = sp < 0 ? (commandLine, "") : (commandLine[..sp], commandLine[(sp + 1)..]);
        }
        return await RunAsync(file, args, elevate: false, showUi: true, ct).ConfigureAwait(true);
    }

    static List<Process> FindRunning(string dir)
    {
        var result = new List<Process>();
        var prefix = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                var path = proc.MainModule?.FileName;
                if (path != null && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { result.Add(proc); continue; }
            }
            catch { }
            proc.Dispose();
        }
        return result;
    }

    static async Task CloseAsync(List<Process> procs)
    {
        foreach (var p in procs) { try { p.CloseMainWindow(); } catch { } }
        for (int i = 0; i < 20 && procs.Any(p => !p.HasExitedSafe()); i++) await Task.Delay(250).ConfigureAwait(true);
        foreach (var p in procs)
        {
            try { if (!p.HasExitedSafe()) p.Kill(true); } catch { }
            p.Dispose();
        }
        await Task.Delay(300).ConfigureAwait(true);
    }

    static void TryDelete(string f) { try { File.Delete(f); } catch { } }

    public void Dispose() => _http.Dispose();
}

static class ProcessExt
{
    public static bool HasExitedSafe(this Process p) { try { return p.HasExited; } catch { return true; } }
}
