using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace KreatonPackages;

public sealed record UninstallEntry(
    string KeyName, string DisplayName, string? Version, string? UninstallString, string? QuietUninstallString, bool IsMsi,
    string? DisplayIcon = null, string? InstallLocation = null);

/// <summary>Finds out what is installed – by looking at disk and the registry only.</summary>
public static class InstalledApps
{
    public static string LocalAppData { get; } = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static string PortableRoot { get; } = Path.Combine(AppSettings.DataDir, "apps");

    public static List<UninstallEntry> ScanRegistry()
    {
        var list = new List<UninstallEntry>();
        void Scan(RegistryHive hive, RegistryView view)
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var u = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                if (u == null) return;
                foreach (var name in u.GetSubKeyNames())
                {
                    try
                    {
                        using var k = u.OpenSubKey(name);
                        if (k?.GetValue("DisplayName") is not string dn || string.IsNullOrWhiteSpace(dn)) continue;
                        list.Add(new UninstallEntry(
                            name, dn,
                            k.GetValue("DisplayVersion") as string,
                            k.GetValue("UninstallString") as string,
                            k.GetValue("QuietUninstallString") as string,
                            k.GetValue("WindowsInstaller") is int wi && wi == 1,
                            k.GetValue("DisplayIcon") as string,
                            k.GetValue("InstallLocation") as string));
                    }
                    catch { }
                }
            }
            catch { }
        }
        Scan(RegistryHive.CurrentUser, RegistryView.Default);
        Scan(RegistryHive.LocalMachine, RegistryView.Registry64);
        Scan(RegistryHive.LocalMachine, RegistryView.Registry32);
        return list;
    }

    static string Norm(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public static InstalledInfo? Detect(PackageItem p, List<UninstallEntry> registry)
    {
        var ids = new[] { p.PackId, p.Repo }.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var id in ids)
        {
            // 1) Velopack per-user install: %LocalAppData%\{packId}\Update.exe
            var vdir = Path.Combine(LocalAppData, id);
            var upd = Path.Combine(vdir, "Update.exe");
            if (File.Exists(upd))
                return new InstalledInfo(InstallKind.Velopack, ReadSqVersion(vdir), vdir, upd);

            // 2) Portable copy that this tool extracted itself
            var pdir = Path.Combine(PortableRoot, id);
            var marker = Path.Combine(pdir, ".version");
            if (File.Exists(marker))
                return new InstalledInfo(InstallKind.Portable, File.ReadAllText(marker).Trim(), pdir);
        }

        // 3) MSI / classic installers: match by Add/Remove Programs display name
        foreach (var id in ids)
        {
            var n = Norm(id);
            var e = registry.FirstOrDefault(r => Norm(r.DisplayName) == n);
            if (e == null) continue;
            // Velopack registers under its pack id, which can differ from the repo name: use its own folder then
            var vdir = Path.Combine(LocalAppData, e.KeyName);
            var upd = Path.Combine(vdir, "Update.exe");
            if (File.Exists(upd))
                return new InstalledInfo(InstallKind.Velopack, ReadSqVersion(vdir) ?? e.Version, vdir, upd);
            return new InstalledInfo(InstallKind.Registry, e.Version, e.InstallLocation, null,
                e.UninstallString, e.QuietUninstallString, e.IsMsi, e.KeyName, LaunchExeOf(e));
        }
        return null;
    }

    /// <summary>The program's exe for a classic install: its Add/Remove Programs icon, if that is an exe and not an uninstaller.</summary>
    static string? LaunchExeOf(UninstallEntry e)
    {
        try
        {
            var icon = e.DisplayIcon?.Split(',')[0].Trim().Trim('"');
            if (string.IsNullOrEmpty(icon) || !icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(icon)) return null;
            var name = Path.GetFileName(icon);
            if (name.Contains("unins", StringComparison.OrdinalIgnoreCase) || name.Contains("setup", StringComparison.OrdinalIgnoreCase)) return null;
            return icon;
        }
        catch { return null; }
    }

    static string? ReadSqVersion(string vdir)
    {
        try
        {
            var f = Path.Combine(vdir, "current", "sq.version");
            if (!File.Exists(f)) return null;
            var m = Regex.Match(File.ReadAllText(f), @"<version>\s*([^<\s]+)\s*</version>", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Split('+')[0] : null;
        }
        catch { return null; }
    }
}
