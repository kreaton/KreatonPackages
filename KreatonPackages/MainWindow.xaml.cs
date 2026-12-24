using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace KreatonPackages;

/// <summary>
/// A small personal store: the programs as cards like the store web page (icon, name, tagline, description, tags, colour),
/// each with one big button that installs, updates or opens it.
/// </summary>
public partial class MainWindow : Window
{
    enum Filter { All, Installed, Updates, Available, Beta }

    readonly AppSettings _settings = AppSettings.Load();
    readonly ManifestService _manifest = new();
    readonly CatalogService _catalog = new();
    readonly InstallService _installer = new();
    readonly ObservableCollection<PackageItem> _items = new();
    readonly ICollectionView _view;
    CancellationTokenSource? _loadCts;
    bool _loading;
    Filter _filter = Filter.All;
    string? _tag;
    /// <summary>Released within this many days; negative: longer ago than that; 0: any time.</summary>
    int _releasedDays;
    DateTimeOffset? _generated;

    public MainWindow()
    {
        InitializeComponent();

        _installer.Confirm = msg => Dispatcher.InvokeAsync(() =>
            MessageBox.Show(this, msg, "Kreaton Packages", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes).Task;

        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = FilterItem;
        Cards.ItemsSource = _view;
        SortBox.SelectedItem = SortBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _settings.SortBy)
                               ?? SortBox.Items[0];
        ApplySort();

        InputBindings.Add(new KeyBinding(new RelayCommand(() => { SearchBox.Focus(); SearchBox.SelectAll(); }), Key.F, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(async () => await RefreshAsync()), Key.F5, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new RelayCommand(() => About_Click(this, new RoutedEventArgs())), Key.F1, ModifierKeys.None));
        SearchBox.KeyDown += (_, e) => { if (e.Key == Key.Escape) SearchBox.Clear(); };
    }

    // ------------------------------------------------------------------ loading

    async void Window_Loaded(object sender, RoutedEventArgs e) => await LoadAsync();

    async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    /// <summary>Fetches the list again and explains what that does: it doesn't look for new releases on GitHub.</summary>
    async Task RefreshAsync()
    {
        if (!await LoadAsync()) return;
        string rebuilt = _generated is { } g ? $" It was last rebuilt on {g.LocalDateTime:d MMM yyyy} at {g.LocalDateTime:HH:mm}." : "";
        MessageBox.Show(this,
            $"The list of apps was fetched again.{rebuilt}\n\n" +
            "Refresh doesn't look for new releases itself. The list is rebuilt by an administrator, or automatically at about 0:00, 6:00, 12:00 and 18:00 CET/CEST. Check later for app versions released after the last rebuild of the list.\n\n" +
            "All the apps update themselves either on load or on exit.",
            "Refresh", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>Returns true if the list was fetched, false if that failed, was cancelled or the saved list is shown instead.</summary>
    async Task<bool> LoadAsync()
    {
        if (_loading) return false;
        _loading = true;
        RefreshButton.IsEnabled = false;
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;

        try
        {
            SetStatus("Loading the apps…");
            var catalogTask = _catalog.LoadAsync(_settings.CatalogUrl, ct);
            ManifestResult result;
            try
            {
                result = await _manifest.LoadAsync(_settings.ManifestUrl, ct);
            }
            catch (OperationCanceledException) { return false; }
            catch (Exception ex)
            {
                SetStatus("Could not load the list of apps: " + ex.Message);
                return false;
            }
            Catalog catalog;
            try { catalog = await catalogTask; }
            catch (OperationCanceledException) { return false; }
            catch (Exception) { catalog = Catalog.Empty; }

            if (catalog.Header is { } h)
            {
                if (h.Title.Length > 0) TitleText.Text = h.Title;
            }

            var m = result.Manifest;
            // Re-use existing card objects so running operations keep their state.
            var byName = _items.ToDictionary(i => i.Repo, StringComparer.OrdinalIgnoreCase);
            var registry = InstalledApps.ScanRegistry();
            var rows = new List<PackageItem>();
            foreach (var entry in m.Entries)
            {
                var it = byName.TryGetValue(entry.Repo.Name, out var existing) ? existing : new PackageItem(entry.Repo);
                it.Apply(entry.Release);
                it.ApplyCard(catalog.Entries.GetValueOrDefault(entry.Repo.Name));
                if (!it.Busy) it.Installed = InstalledApps.Detect(it, registry);
                it.ApplyInstalledIcon();
                it.RaiseAll();
                rows.Add(it);
            }

            _items.Clear();
            foreach (var it in rows) _items.Add(it);
            _generated = m.Generated;
            Refilter();

            int shown = _items.Count(i => i.IsInteresting);
            var notes = new List<string>();
            if (result.Warning != null) notes.Add(result.Warning);
            if (catalog.Entries.Count == 0) notes.Add("the store page couldn't be read, so the cards are plain");
            SetStatus($"{shown} app{(shown == 1 ? "" : "s")} available" + (notes.Count > 0 ? " – " + string.Join("; ", notes) : ""));
            return !result.FromCache;
        }
        finally
        {
            RefreshButton.IsEnabled = true;
            _loading = false;
        }
    }

    // ------------------------------------------------------------------ actions

    static PackageItem ItemOf(object sender) => (PackageItem)((FrameworkElement)sender).DataContext;

    async void Primary_Click(object sender, RoutedEventArgs e)
    {
        var it = ItemOf(sender);
        switch (it.Primary)
        {
            case PrimaryAction.Install:
                await RunOperation(it, () => _installer.InstallAsync(it), "install");
                break;
            case PrimaryAction.Update when it.IsSelf:
                await Updater.CheckNowAsync(this);   // closes the app, and Velopack updates and restarts it
                break;
            case PrimaryAction.Update:
                await RunOperation(it, () => _installer.InstallAsync(it), "update");
                break;
        }
    }

    void Launch_Click(object sender, RoutedEventArgs e)
    {
        var it = ItemOf(sender);
        try { _installer.Launch(it); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not launch " + it.Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        var it = ItemOf(sender);
        if (MessageBox.Show(this, $"Uninstall {it.Title}?", "Kreaton Packages",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await RunOperation(it, () => _installer.UninstallAsync(it), "uninstall");
    }

    void Video_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender).VideoUri is { } u) Open(u);
    }

    void ReadMore_Click(object sender, RoutedEventArgs e) => Open(ItemOf(sender).HtmlUri);

    async void UpdateAll_Click(object sender, RoutedEventArgs e)
    {
        // This app updates itself in the background, and installs the new version when it closes
        foreach (var it in _items.Where(i => i.UpdateAvailable && !i.Busy && !i.IsSelf).ToList())
            await RunOperation(it, () => _installer.InstallAsync(it), "update", showErrors: false);
    }

    async Task RunOperation(PackageItem it, Func<Task> work, string verb, bool showErrors = true)
    {
        try
        {
            await work();
            SetStatus($"{it.Title}: {verb} finished.");
        }
        catch (OperationCanceledException ex)
        {
            SetStatus(string.IsNullOrEmpty(ex.Message) || ex.Message.StartsWith("The operation") ? $"{it.Title}: {verb} cancelled." : ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus($"{it.Title}: {verb} failed – {ex.Message}");
            if (showErrors)
                MessageBox.Show(this, ex.Message, $"Could not {verb} {it.Title}", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            it.ClearBusy();
            it.Installed = InstalledApps.Detect(it, InstalledApps.ScanRegistry());
            it.ApplyInstalledIcon();
            it.RaiseAll();
            Refilter();
        }
    }

    // ------------------------------------------------------------------ filtering and counts

    bool FilterItem(object o)
    {
        var it = (PackageItem)o;
        if (!_settings.ShowAll && !it.IsInteresting) return false;
        bool keep = _filter switch
        {
            Filter.Installed => it.IsInstalled,
            Filter.Updates => it.UpdateAvailable,
            Filter.Available => !it.IsInstalled && it.HasPackage,
            Filter.Beta => it.IsBeta,
            _ => true,
        };
        return keep && MatchesTagAndSearch(it);
    }

    /// <summary>The tag picked on a card and the search text; the chips count within these.</summary>
    bool MatchesTagAndSearch(PackageItem it)
    {
        if (_tag != null && !it.Tags.Contains(_tag, StringComparer.OrdinalIgnoreCase)) return false;
        if (_releasedDays != 0)
        {
            if (it.ReleaseAgeDays is not { } age) return false;
            if (_releasedDays > 0 ? age > _releasedDays : age <= -_releasedDays) return false;
        }
        var q = SearchBox.Text?.Trim();
        if (string.IsNullOrEmpty(q)) return true;
        return it.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               it.Repo.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               it.Tagline.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               it.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               it.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase));
    }

    void Chip_Checked(object sender, RoutedEventArgs e)
    {
        _filter = sender == ChipInstalled ? Filter.Installed
            : sender == ChipUpdates ? Filter.Updates
            : sender == ChipAvailable ? Filter.Available
            : sender == ChipBeta ? Filter.Beta
            : Filter.All;
        if (_view != null) Refilter();
    }

    /// <summary>A tag on a card: show only the programs with that tag (click the gold chip to drop it).</summary>
    void Tag_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not string tag) return;
        _tag = string.Equals(_tag, tag, StringComparison.OrdinalIgnoreCase) ? null : tag;
        Refilter();
        Scroller.ScrollToTop();
    }

    void ClearTag_Click(object sender, RoutedEventArgs e)
    {
        _tag = null;
        Refilter();
    }

    void SortBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_view == null || SortBox.SelectedItem is not ComboBoxItem { Tag: string by }) return;
        _settings.SortBy = by;
        _settings.Save();
        ApplySort();
    }

    void ApplySort()
    {
        var by = (SortBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "Store";
        using (_view.DeferRefresh())
        {
            _view.SortDescriptions.Clear();
            void Add(string property, ListSortDirection d = ListSortDirection.Ascending) =>
                _view.SortDescriptions.Add(new SortDescription(property, d));
            switch (by)
            {
                case "Name": break;
                case "Newest": Add(nameof(PackageItem.Published), ListSortDirection.Descending); break;
                case "Oldest": Add(nameof(PackageItem.Published)); break;
                case "State": Add(nameof(PackageItem.StateRank)); Add(nameof(PackageItem.SortOrder)); break;
                default: Add(nameof(PackageItem.SortOrder)); break;
            }
            Add(nameof(PackageItem.Title));
        }
    }

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Refilter();
    }

    void ReleasedBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReleasedBox.SelectedItem is not ComboBoxItem { Tag: string days }) return;
        _releasedDays = int.Parse(days);
        Refilter();
    }

    void Refilter()
    {
        if (_view == null) return;
        _view.Refresh();

        var listed = _items.Where(i => _settings.ShowAll || i.IsInteresting).ToList();
        int installed = listed.Count(i => i.IsInstalled);
        int updates = listed.Count(i => i.UpdateAvailable && !i.Busy);
        var scope = listed.Where(MatchesTagAndSearch).ToList();
        ChipAll.Content = $"All  {scope.Count}";
        ChipInstalled.Content = $"Installed  {scope.Count(i => i.IsInstalled)}";
        ChipUpdates.Content = $"Updates  {scope.Count(i => i.UpdateAvailable && !i.Busy)}";
        ChipAvailable.Content = $"Not installed  {scope.Count(i => !i.IsInstalled && i.HasPackage)}";
        int betas = scope.Count(i => i.IsBeta);
        ChipBeta.Content = $"Beta  {betas}";
        ChipBeta.Visibility = betas > 0 || _filter == Filter.Beta ? Visibility.Visible : Visibility.Collapsed;
        TagChip.Visibility = _tag != null ? Visibility.Visible : Visibility.Collapsed;
        TagChipText.Text = _tag != null ? $"Tag: {_tag}   ✕" : "";

        UpdateAllButton.IsEnabled = updates > 0;
        UpdateAllButton.Content = updates > 0 ? $"Update all ({updates})" : "Update all";

        var facts = new List<string> { $"{listed.Count} programs", $"{installed} installed" };
        if (updates > 0) facts.Add(updates == 1 ? "1 update waiting" : $"{updates} updates waiting");
        FactsText.Text = string.Join("  ·  ", facts);
        RebuiltText.Text = _generated is { } g ? $"App list rebuilt {g.LocalDateTime:d MMM yyyy HH:mm}" : "";

        bool none = _view.IsEmpty && _items.Count > 0;
        EmptyText.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = !string.IsNullOrWhiteSpace(SearchBox.Text) ? $"Nothing matches “{SearchBox.Text.Trim()}”."
            : _tag != null ? $"Nothing tagged “{_tag}” here."
            : _releasedDays != 0 ? "No release in that time."
            : _filter == Filter.Updates ? "Everything is up to date."
            : _filter == Filter.Installed ? "Nothing installed yet."
            : "Nothing here.";
    }

    // ------------------------------------------------------------------ title bar

    void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>A maximized window reaches past the screen by its resize border; pull the content back inside.</summary>
    void Window_StateChanged(object? sender, EventArgs e)
    {
        bool maximized = WindowState == WindowState.Maximized;
        var border = SystemParameters.WindowResizeBorderThickness;
        WindowRoot.Margin = maximized
            ? new Thickness(border.Left + 4, border.Top + 4, border.Right + 4, border.Bottom + 4)
            : new Thickness(0);
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        string name = maximized ? "Restore" : "Maximize";
        MaximizeButton.ToolTip = name;
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, name);
    }

    /// <summary>The app was started again: show this window instead, as large as it was before it was minimized.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this);
        Activate();
        Topmost = true;
        Topmost = false;
    }

    // ------------------------------------------------------------------ misc

    void SetStatus(string text) => StatusText.Text = text;

    static void Open(Uri uri)
    {
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
    }

    void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    async void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SettingsWindow(_settings) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        Refilter();
        await LoadAsync();
    }

    void Window_Closing(object? sender, CancelEventArgs e)
    {
        _loadCts?.Cancel();
    }

    sealed class RelayCommand(Action run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => run();
    }
}
