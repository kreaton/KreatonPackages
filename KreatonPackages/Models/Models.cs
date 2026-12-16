using System.Text.RegularExpressions;

namespace KreatonPackages;

public sealed record RepoInfo(string Name, string? Description, string? Language, string HtmlUrl);

public sealed record ReleaseAsset(string Name, long Size, string Url, string? Digest);

public sealed record ReleaseInfo(string Tag, string? Title, DateTimeOffset? Published, List<ReleaseAsset> Assets, bool Prerelease = false);

public enum PackageKind { None, VelopackSetup, Msi, GenericExe, Portable }

public enum InstallKind { Velopack, Portable, Registry }

/// <summary>What is currently installed on this PC.</summary>
public sealed record InstalledInfo(
    InstallKind Kind,
    string? Version,
    string? Dir,
    string? UpdateExe = null,
    string? UninstallString = null,
    string? QuietUninstallString = null,
    bool IsMsi = false,
    string? KeyName = null,
    string? LaunchExe = null);

public static class VersionUtil
{
    static readonly Regex Rx = new(@"(\d+(?:\.\d+){0,3})(?:-([0-9A-Za-z.\-]+))?", RegexOptions.Compiled);

    public static string Clean(string? v) => (v ?? "").Trim().TrimStart('v', 'V');

    public static int Compare(string? a, string? b)
    {
        var ma = Rx.Match(a ?? "");
        var mb = Rx.Match(b ?? "");
        if (!ma.Success || !mb.Success)
            return string.Compare(Clean(a), Clean(b), StringComparison.OrdinalIgnoreCase);

        var pa = Parts(ma.Groups[1].Value);
        var pb = Parts(mb.Groups[1].Value);
        for (int i = 0; i < 4; i++)
        {
            int c = pa[i].CompareTo(pb[i]);
            if (c != 0) return c;
        }
        bool preA = ma.Groups[2].Success, preB = mb.Groups[2].Success;
        if (preA != preB) return preA ? -1 : 1;          // 1.0.0 > 1.0.0-beta
        return string.CompareOrdinal(ma.Groups[2].Value, mb.Groups[2].Value);
    }

    static long[] Parts(string s)
    {
        var r = new long[4];
        var split = s.Split('.');
        for (int i = 0; i < 4 && i < split.Length; i++) long.TryParse(split[i], out r[i]);
        return r;
    }
}

public static class PackageSelector
{
    static readonly Regex VelopackSetup = new(@"^(?<id>.+)-(?<ch>[^-]+)-Setup\.exe$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex VelopackPortable = new(@"^(?<id>.+)-(?<ch>[^-]+)-Portable\.zip$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SetupExe = new(@"(setup|install(er)?).*\.exe$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static (ReleaseAsset? Asset, PackageKind Kind, string PackId) Pick(ReleaseInfo rel, string repo)
    {
        var assets = rel.Assets;
        bool velopack = assets.Any(a =>
            a.Name.Equals("RELEASES", StringComparison.OrdinalIgnoreCase) ||
            a.Name.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase) ||
            (a.Name.StartsWith("releases.", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)));

        var setup = Best(assets.Where(a => SetupExe.IsMatch(a.Name)));
        if (setup != null)
        {
            var m = VelopackSetup.Match(setup.Name);
            return (setup, velopack ? PackageKind.VelopackSetup : PackageKind.GenericExe,
                velopack && m.Success ? m.Groups["id"].Value : repo);
        }

        var msi = Best(assets.Where(a => a.Name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase)));
        if (msi != null) return (msi, PackageKind.Msi, repo);

        var zip = Best(assets.Where(a =>
            a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
            !a.Name.Contains("source", StringComparison.OrdinalIgnoreCase) &&
            (a.Name.Contains("portable", StringComparison.OrdinalIgnoreCase) || a.Name.Contains("win", StringComparison.OrdinalIgnoreCase))));
        if (zip != null)
        {
            var m = VelopackPortable.Match(zip.Name);
            return (zip, PackageKind.Portable, velopack && m.Success ? m.Groups["id"].Value : repo);
        }

        return (null, PackageKind.None, repo);
    }

    static ReleaseAsset? Best(IEnumerable<ReleaseAsset> candidates) =>
        candidates.OrderByDescending(Score).FirstOrDefault();

    static int Score(ReleaseAsset a)
    {
        var n = a.Name.ToLowerInvariant();
        bool arm = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64;
        int s = 0;
        if (n.Contains("arm64")) s += arm ? 3 : -5;
        if (n.Contains("x64") || n.Contains("amd64") || n.Contains("win64")) s += arm ? 0 : 2;
        if (n.Contains("x86") && !n.Contains("x86_64")) s -= 1;
        if (n.Contains("win")) s += 1;
        return s;
    }
}
