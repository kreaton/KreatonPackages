using System.Net;
using System.Text.RegularExpressions;

namespace KreatonPackages;

/// <summary>One app card from the store page: what the page shows about the program.</summary>
public sealed record CatalogEntry(
    string Repo, int Order, string Title, string Tagline, string Description, List<string> Tags,
    int Accent, string? IconPath, Uri? Video);

/// <summary>The page's own heading, shown at the top of the app.</summary>
public sealed record CatalogHeader(string Kicker, string Title, string Lead);

public sealed record Catalog(CatalogHeader? Header, Dictionary<string, CatalogEntry> Entries)
{
    public static readonly Catalog Empty = new(null, new(StringComparer.OrdinalIgnoreCase));
}

/// <summary>
/// Reads the app cards (icon, name, tagline, description, tags, colour, video) from the store web page, so the app shows
/// the programs the same way the page does and stays in step with it without a second list to keep. The page and its
/// icons are cached, so the cards also look right offline. Anything the page doesn't describe still gets a plain card.
/// </summary>
public sealed class CatalogService : IDisposable
{
    readonly HttpClient _http;
    static string Folder => Path.Combine(AppSettings.DataDir, "catalog");
    static string PagePath => Path.Combine(Folder, "index.html");
    static string ImageFolder => Path.Combine(Folder, "images");

    public CatalogService()
    {
        _http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KreatonPackages/1.1");
    }

    /// <summary>The cards from the page, or from the last copy when offline; empty when neither works.</summary>
    public async Task<Catalog> LoadAsync(string pageUrl, CancellationToken ct)
    {
        string? html = null;
        try
        {
            html = await _http.GetStringAsync(pageUrl, ct).ConfigureAwait(false);
            if (!html.Contains("<article", StringComparison.OrdinalIgnoreCase)) html = null;   // not the store page
            else
            {
                Directory.CreateDirectory(Folder);
                await File.WriteAllTextAsync(PagePath, html, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { }
        bool online = html != null;
        if (html == null)
        {
            try { html = File.Exists(PagePath) ? await File.ReadAllTextAsync(PagePath, ct).ConfigureAwait(false) : null; }
            catch (Exception) { }
        }
        if (html == null) return Catalog.Empty;

        var (header, cards) = Parse(html);
        var baseUri = new Uri(pageUrl);
        var entries = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
        await Parallel.ForEachAsync(cards, new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = ct }, async (c, token) =>
        {
            var icon = c.Icon is null ? null : await IconAsync(new Uri(baseUri, c.Icon), online, token).ConfigureAwait(false);
            lock (entries) entries.TryAdd(c.Entry.Repo, c.Entry with { IconPath = icon });
        }).ConfigureAwait(false);
        return new Catalog(header, entries);
    }

    /// <summary>The icon from the cache; downloaded when missing, or when online and more than a week old.</summary>
    async Task<string?> IconAsync(Uri url, bool online, CancellationToken ct)
    {
        var file = Path.Combine(ImageFolder, Path.GetFileName(url.LocalPath));
        bool have = File.Exists(file);
        if (have && (!online || File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-7))) return file;
        if (!online) return null;
        try
        {
            var bytes = await _http.GetByteArrayAsync(url, ct).ConfigureAwait(false);
            Directory.CreateDirectory(ImageFolder);
            await File.WriteAllBytesAsync(file, bytes, ct).ConfigureAwait(false);
            return file;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return have ? file : null; }
    }

    // ------------------------------------------------------------------ parsing the page

    internal sealed record Card(CatalogEntry Entry, string? Icon);

    static readonly Regex Article = new(@"<article\b[^>]*class=""[^""]*\bcard\b(?<cls>[^""]*)""[^>]*>(?<body>.*?)</article>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Accent = new(@"\bc(\d+)\b", RegexOptions.Compiled);
    static readonly Regex Img = new(@"<img\b[^>]*class=""[^""]*\bicon\b[^""]*""[^>]*src=""(?<src>[^""]+)""|<img\b[^>]*src=""(?<src>[^""]+)""[^>]*class=""[^""]*\bicon\b",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex MainLink = new(@"<a\b[^>]*class=""[^""]*main-link[^""]*""[^>]*href=""(?<href>[^""]+)""[^>]*>(?<title>.*?)</a>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Orig = new(@"<span\b[^>]*class=""orig""[^>]*>(?<t>.*?)</span>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Para = new(@"<p\b[^>]*>(?<t>.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex TagList = new(@"<ul\b[^>]*class=""tags""[^>]*>(?<t>.*?)</ul>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Li = new(@"<li\b[^>]*>(?<t>.*?)</li>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Video = new(@"href=""(?<href>https://(?:youtu\.be|(?:www\.)?youtube\.com)/[^""]+)""", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex RepoOf = new(@"github\.com/[^/""]+/(?<repo>[^/""#?]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Kicker = new(@"<p\b[^>]*class=""kicker""[^>]*>(?<t>.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex H1 = new(@"<h1\b[^>]*>(?<t>.*?)</h1>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Lead = new(@"<p\b[^>]*class=""lead""[^>]*>(?<t>.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex AnyTag = new(@"<[^>]+>", RegexOptions.Compiled);
    static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    static string Text(string html) => Spaces.Replace(WebUtility.HtmlDecode(AnyTag.Replace(html, "")), " ").Trim();

    internal static (CatalogHeader?, List<Card>) Parse(string html)
    {
        CatalogHeader? header = null;
        if (H1.Match(html) is { Success: true } h1)
            header = new CatalogHeader(
                Kicker.Match(html) is { Success: true } k ? Text(k.Groups["t"].Value) : "",
                Text(h1.Groups["t"].Value),
                Lead.Match(html) is { Success: true } l ? Text(l.Groups["t"].Value) : "");

        var cards = new List<Card>();
        int order = 0;
        foreach (Match a in Article.Matches(html))
        {
            var body = a.Groups["body"].Value;
            var link = MainLink.Match(body);
            if (!link.Success || RepoOf.Match(link.Groups["href"].Value) is not { Success: true } repo) continue;
            var tags = TagList.Match(body) is { Success: true } ul
                ? Li.Matches(ul.Groups["t"].Value).Select(m => Text(m.Groups["t"].Value)).Where(t => t.Length > 0).ToList()
                : [];
            var entry = new CatalogEntry(
                Repo: repo.Groups["repo"].Value,
                Order: order++,
                Title: Text(link.Groups["title"].Value),
                Tagline: Orig.Match(body) is { Success: true } o ? Text(o.Groups["t"].Value) : "",
                Description: Para.Match(body) is { Success: true } p ? Text(p.Groups["t"].Value) : "",
                Tags: tags,
                Accent: Accent.Match(a.Groups["cls"].Value) is { Success: true } c ? int.Parse(c.Groups[1].Value) : 0,
                IconPath: null,
                Video: Video.Match(body) is { Success: true } v && Uri.TryCreate(v.Groups["href"].Value, UriKind.Absolute, out var vu) ? vu : null);
            cards.Add(new Card(entry, Img.Match(body) is { Success: true } img ? WebUtility.HtmlDecode(img.Groups["src"].Value) : null));
        }
        return (header, cards);
    }

    public void Dispose() => _http.Dispose();
}
