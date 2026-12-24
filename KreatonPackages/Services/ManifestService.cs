using System.Net;
using System.Text.Json;

namespace KreatonPackages;

public sealed record ManifestEntry(RepoInfo Repo, ReleaseInfo Release);

public sealed record Manifest(string Owner, DateTimeOffset? Generated, List<ManifestEntry> Entries);

public sealed record ManifestResult(Manifest Manifest, bool FromCache, string? Warning);

/// <summary>
/// Reads packages.json (rebuilt four times a day by a GitHub Action) from a plain URL, e.g. raw.githubusercontent.com.
/// One small request, no API, no rate limit. Falls back to the last downloaded copy when offline.
/// </summary>
public sealed class ManifestService : IDisposable
{
    readonly HttpClient _http;
    readonly string _bodyPath = Path.Combine(AppSettings.DataDir, "packages.cache.json");
    readonly string _etagPath = Path.Combine(AppSettings.DataDir, "packages.cache.etag");

    public ManifestService()
    {
        _http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KreatonPackages/1.1");
    }

    public async Task<ManifestResult> LoadAsync(string url, CancellationToken ct)
    {
        string? cached = ReadCache(url);
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
            if (cached != null && File.Exists(_etagPath) && File.ReadAllLines(_etagPath) is [var u, var etag] && u == url)
                req.Headers.TryAddWithoutValidation("If-None-Match", etag);

            using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);

            if (resp.StatusCode == HttpStatusCode.NotModified && cached != null)
                return new ManifestResult(Parse(cached), false, null);

            if (resp.StatusCode == HttpStatusCode.NotFound)
                throw new InvalidOperationException(
                    "packages.json was not found at that address. Check the URL in Settings, and that the workflow that writes it has run once.");

            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var manifest = Parse(body);               // throws if it isn't a valid manifest – never cache garbage
            WriteCache(url, body, resp.Headers.ETag?.ToString());
            return new ManifestResult(manifest, false, null);
        }
        catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException) && !ct.IsCancellationRequested && cached != null)
        {
            return new ManifestResult(Parse(cached), true, "Offline – showing the last downloaded list.");
        }
    }

    static Manifest Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var owner = Str(root, "owner") ?? "";
        DateTimeOffset? generated = Str(root, "generated") is { } g && DateTimeOffset.TryParse(g, out var gd) ? gd : null;

        var entries = new List<ManifestEntry>();
        if (root.TryGetProperty("packages", out var pkgs))
        {
            foreach (var p in pkgs.EnumerateArray())
            {
                var name = Str(p, "name");
                var url = Str(p, "url");
                if (name == null || url == null) continue;

                var assets = new List<ReleaseAsset>();
                if (p.TryGetProperty("assets", out var arr))
                    foreach (var a in arr.EnumerateArray())
                    {
                        var an = Str(a, "name"); var au = Str(a, "url");
                        if (an == null || au == null) continue;
                        assets.Add(new ReleaseAsset(an, a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var s) ? s : 0, au, Str(a, "digest")));
                    }

                DateTimeOffset? published = Str(p, "published") is { } pd && DateTimeOffset.TryParse(pd, out var pdt) ? pdt : null;
                entries.Add(new ManifestEntry(
                    new RepoInfo(name, Str(p, "description"), Str(p, "language"), url),
                    new ReleaseInfo(Str(p, "tag") ?? "", null, published, assets,
                        Prerelease: p.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True)));
            }
        }
        return new Manifest(owner, generated, entries);
    }

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    string? ReadCache(string url)
    {
        try
        {
            if (!File.Exists(_bodyPath) || !File.Exists(_etagPath)) return null;
            var lines = File.ReadAllLines(_etagPath);
            return lines.Length >= 1 && lines[0] == url ? File.ReadAllText(_bodyPath) : null;   // cache belongs to another URL
        }
        catch { return null; }
    }

    void WriteCache(string url, string body, string? etag)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.DataDir);
            File.WriteAllText(_bodyPath, body);
            File.WriteAllLines(_etagPath, [url, etag ?? ""]);
        }
        catch { }
    }

    public void Dispose() => _http.Dispose();
}
