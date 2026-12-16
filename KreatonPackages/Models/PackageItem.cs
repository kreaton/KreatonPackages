using System.Windows;
using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KreatonPackages;

public enum CheckState { Pending, Checking, NoRelease, NotChecked, Failed, Ready }

/// <summary>What the big button on a card does.</summary>
public enum PrimaryAction { None, Install, Update }

public sealed class PackageItem : INotifyPropertyChanged
{
    public PackageItem(RepoInfo repo)
    {
        Repo = repo.Name;
        _repoDescription = repo.Description ?? "";
        Language = repo.Language ?? "";
        HtmlUri = new Uri(repo.HtmlUrl);
        PackId = repo.Name;
    }

    public string Repo { get; }
    readonly string _repoDescription;

    // ---- the card, from the store page when it describes this program ----
    public CatalogEntry? Card { get; private set; }
    public string Title => Card?.Title is { Length: > 0 } t ? t : Repo;
    public string Tagline => Card?.Tagline ?? "";
    public bool HasTagline => Tagline.Length > 0;
    public string Description => Card?.Description is { Length: > 0 } d ? d : _repoDescription;
    public IReadOnlyList<string> Tags => Card?.Tags ?? (Language.Length > 0 ? [Language] : []);
    public Uri? VideoUri => Card?.Video;
    public bool HasVideo => VideoUri != null;
    public ImageSource? Icon { get; private set; }
    public bool HasIcon => Icon != null;
    public string Monogram => Repo.Length > 0 ? Repo[..1].ToUpperInvariant() : "?";
    /// <summary>Programs the page shows come first, in its order; the rest follow by name.</summary>
    public int SortOrder => Card?.Order ?? 10_000;
    public Brush Accent { get; private set; } = Palette[0];

    // The page's card colours (.c1 to .c12)
    static readonly Brush[] Palette = new[]
    {
        "#e03131", "#1c7ed6", "#2f9e44", "#e67700", "#7950f2", "#e8590c",
        "#0c8599", "#e64980", "#3b5bdb", "#8c1f3c", "#1d7a4b", "#c8102e",
    }.Select(c => { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return (Brush)b; }).ToArray();

    public void ApplyCard(CatalogEntry? card)
    {
        Card = card;
        int accent = card?.Accent ?? 0;
        Accent = accent >= 1 && accent <= Palette.Length
            ? Palette[accent - 1]
            : Palette[(int)((uint)StringComparer.OrdinalIgnoreCase.GetHashCode(Repo) % Palette.Length)];
        Icon = null;
        _iconFromCard = false;
        if (card?.IconPath is { } path && File.Exists(path))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;   // read it now, so the cache file isn't held open
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                Icon = bmp;
                _iconFromCard = true;
            }
            catch (Exception) { }
        }
        RaiseAll();
    }

    bool _iconFromCard;
    string? _iconExe;

    /// <summary>
    /// When the store page has no icon for the program, the icon of its installed exe (the real one) instead of the
    /// initial. Call after <see cref="Installed"/> is known.
    /// </summary>
    public void ApplyInstalledIcon()
    {
        if (_iconFromCard) return;
        var exe = InstalledExe();
        if (exe == _iconExe) return;
        _iconExe = exe;
        Icon = exe != null ? ShellIcon.Load(exe) : null;
        RaiseAll();
    }

    string? InstalledExe()
    {
        try
        {
            if (Installed?.LaunchExe is { } launch && File.Exists(launch)) return launch;
            if (Installed?.Dir is not { } dir || !Directory.Exists(dir)) return null;
            // Velopack keeps a small starter exe with the program's icon next to Update.exe; a portable copy has its exe there
            return Directory.EnumerateFiles(dir, "*.exe", SearchOption.TopDirectoryOnly)
                .FirstOrDefault(f => !Path.GetFileName(f).Equals("Update.exe", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception) { return null; }
    }
    public string Language { get; }
    public Uri HtmlUri { get; }

    public CheckState State { get; private set; } = CheckState.Pending;
    public string? Error { get; private set; }
    public ReleaseInfo? Release { get; private set; }
    public ReleaseAsset? Asset { get; private set; }
    public PackageKind Kind { get; private set; }
    public string PackId { get; private set; }
    public InstalledInfo? Installed { get; set; }

    public bool Busy { get; private set; }
    public string BusyText { get; private set; } = "";
    double _progress;
    bool _indeterminate;
    public double Progress { get => _progress; set { _progress = value; Raise(nameof(Progress)); } }
    public bool Indeterminate { get => _indeterminate; set { _indeterminate = value; Raise(nameof(Indeterminate)); } }

    // ---- derived, bound by the UI ----
    public bool HasPackage => Asset != null;
    /// <summary>The release offered is a GitHub pre-release: the program is still in beta.</summary>
    public bool IsBeta => Release?.Prerelease == true;
    public string LatestVersion => Release != null && HasPackage ? VersionUtil.Clean(Release.Tag) : "—";
    public string InstalledVersion => Installed == null ? "" : (string.IsNullOrWhiteSpace(Installed.Version) ? "?" : VersionUtil.Clean(Installed.Version));

    public bool UpdateAvailable =>
        Installed != null && HasPackage && Release != null &&
        (string.IsNullOrWhiteSpace(Installed.Version) || VersionUtil.Compare(Release.Tag, Installed.Version) > 0);

    public bool ShowInstall => State == CheckState.Ready && HasPackage && Installed == null;
    public bool ShowUpdate => UpdateAvailable;
    /// <summary>The card for Kreaton Packages itself: it is already running, and updates itself (BackgroundUpdate).</summary>
    public bool IsSelf => string.Equals(Repo, BuildInfo.RepoName, StringComparison.OrdinalIgnoreCase);
    public bool ShowUninstall => Installed != null && !IsSelf;
    public bool ShowLaunch => !IsSelf && (Installed is { Kind: InstallKind.Velopack or InstallKind.Portable } or { LaunchExe: not null });
    public bool Idle => !Busy;

    public PrimaryAction Primary =>
        UpdateAvailable ? PrimaryAction.Update :
        ShowInstall ? PrimaryAction.Install : PrimaryAction.None;
    public bool HasPrimary => Primary != PrimaryAction.None;
    public string PrimaryText => Primary switch
    {
        PrimaryAction.Update => "Update",
        PrimaryAction.Install => "Install",
        _ => "",
    };
    public string PrimaryTip => Primary switch
    {
        PrimaryAction.Update => $"Download and install {LatestVersion} (you have {InstalledVersion})",
        PrimaryAction.Install => Asset is { } a ? $"Download {a.Name} ({a.Size / 1048576.0:0.#} MB) from GitHub and install it" : "",
        _ => "",
    };
    /// <summary>The badge beside the release line: installed, update, or nothing to install.</summary>
    public string StateBadge =>
        UpdateAvailable ? (Installed?.Version is { Length: > 0 } ? $"Update · you have {InstalledVersion}" : "Update available") :
        Installed != null ? (IsSelf ? "✓ This app" : "✓ Installed") :
        State == CheckState.Ready && !HasPackage ? "No Windows package" : "";
    public bool HasStateBadge => StateBadge.Length > 0;
    public string StateTip =>
        UpdateAvailable ? $"You have {InstalledVersion}; {LatestVersion} is out" :
        Installed != null ? $"Version {InstalledVersion} is installed and up to date" : "";
    public bool IsInstalled => Installed != null;
    public string UninstallTip => $"Uninstall {Title}";
    public string LaunchTip => $"Start {Title}";
    public string ReadMoreTip => $"Read more on GitHub ({HtmlUri})";

    /// <summary>"Latest 1.0.6 · 15 Dec 2026 · yesterday": the newest release offered and when it came out.</summary>
    public string LatestLine
    {
        get
        {
            if (Release == null || !HasPackage) return "";
            if (Release.Published is not { } p) return $"Latest {LatestVersion}";
            return $"Latest {LatestVersion} · {p.LocalDateTime:d MMM yyyy} · {Age(p)}";
        }
    }
    public string LatestTip => Release?.Published is { } p
        ? $"Latest release {LatestVersion}, published {p.LocalDateTime:dddd d MMMM yyyy HH:mm}" : "";

    /// <summary>Days since the latest release came out; null when it isn't known.</summary>
    public double? ReleaseAgeDays => Release?.Published is { } p ? (DateTimeOffset.Now - p).TotalDays : null;

    static string Age(DateTimeOffset when)
    {
        var days = (DateTime.Today - when.LocalDateTime.Date).Days;
        return days switch
        {
            <= 0 => "today",
            1 => "yesterday",
            < 14 => $"{days} days ago",
            < 60 => $"{days / 7} weeks ago",
            < 365 => $"{days / 30} months ago",
            < 730 => "a year ago",
            _ => $"{days / 365} years ago",
        };
    }

    /// <summary>Said in place of the buttons when there is nothing to do: no Windows package, or still checking.</summary>
    public bool HasNoAction => !HasPrimary && !ShowLaunch && !ShowUninstall;
    public string NoActionText => State == CheckState.Ready && !HasPackage ? "No Windows package in the latest release" : StatusText;

    // ---- for sorting ----
    public DateTimeOffset Published => Release?.Published ?? DateTimeOffset.MinValue;
    /// <summary>Updates first, then the rest installed, then not installed.</summary>
    public int StateRank => UpdateAvailable ? 0 : Installed != null ? 1 : HasPackage ? 2 : 3;
    /// <summary>Shown on the card while something happens or when something went wrong.</summary>
    public bool ShowStatusLine => Busy || State is CheckState.Failed or CheckState.NotChecked;
    public Visibility ProgressVisibility => Busy ? Visibility.Visible : Visibility.Collapsed;

    public string StatusText
    {
        get
        {
            if (Busy) return BusyText;
            if (Installed != null)
                return UpdateAvailable ? "Update available" : "Up to date";
            return State switch
            {
                CheckState.Pending or CheckState.Checking => "Checking…",
                CheckState.NoRelease => "No release",
                CheckState.NotChecked => "Not checked (API limit)",
                CheckState.Failed => "Error: " + Error,
                _ => HasPackage ? "Not installed" : "No Windows package",
            };
        }
    }

    /// <summary>True if this row should be visible when "show all" is off.</summary>
    public bool IsInteresting =>
        Installed != null || State is CheckState.Pending or CheckState.Checking || (State == CheckState.Ready && HasPackage);

    public void SetChecking() { State = CheckState.Checking; RaiseAll(); }
    public void SetNotChecked() { State = CheckState.NotChecked; RaiseAll(); }
    public void SetFailed(string msg) { State = CheckState.Failed; Error = msg; RaiseAll(); }

    public void Apply(ReleaseInfo? rel)
    {
        Release = rel;
        Error = null;
        if (rel == null)
        {
            State = CheckState.NoRelease;
            Asset = null; Kind = PackageKind.None; PackId = Repo;
        }
        else
        {
            (Asset, Kind, PackId) = PackageSelector.Pick(rel, Repo);
            State = CheckState.Ready;
        }
        RaiseAll();
    }

    public void SetBusy(string text, bool indeterminate = true)
    {
        Busy = true; BusyText = text; Progress = 0; Indeterminate = indeterminate; RaiseAll();
    }

    public void SetBusyText(string text, bool indeterminate)
    {
        BusyText = text; Indeterminate = indeterminate; RaiseAll();
    }

    public void ClearBusy() { Busy = false; BusyText = ""; Progress = 0; Indeterminate = false; RaiseAll(); }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public void RaiseAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
