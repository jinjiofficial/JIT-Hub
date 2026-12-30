using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Hub;

public record Cache(string? Etag, string Body);
public sealed class CatalogClient(Store store, HttpClient http)
{
    public const string Url = "https://raw.githubusercontent.com/jinjiofficial/JIT-Hub/main/catalog/catalog.json";
    public static HttpClient Client()
    {
        var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.None }) { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 4 * 1024 * 1024 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("JIT-Hub/1.0"); return http;
    }
    public static string Api(Product p) => "https://api.github.com/repos/" + p.Repository + "/releases?per_page=100";
    public T? Cached<T>(string name, Func<string, T> parse) where T : class?
    {
        try { return parse(store.Load(name, new Cache(null, "")).Body); } catch { return null; }
    }
    public async Task<T> Fetch<T>(string name, string url, Func<string, T> parse, CancellationToken token = default)
    {
        var cache = store.Load(name, new Cache(null, ""));
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (cache.Etag != null) req.Headers.IfNoneMatch.ParseAdd(cache.Etag);
        using var res = await http.SendAsync(req, token).ConfigureAwait(false);
        if (res.StatusCode == HttpStatusCode.NotModified) return parse(cache.Body);
        if ((int)res.StatusCode is 403 or 429) throw new HttpRequestException("rate");
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        var result = parse(body);
        store.Save(name, new Cache(res.Headers.ETag?.ToString(), body));
        return result;
    }
    public static Catalog Parse(string body)
    {
        var cat = Data.Parse<Catalog>(body).Check(); var key = Trust.Keys.PublicKey;
        if (key.Length != 0) throw new InvalidDataException("signature");
        return cat;
    }
    public static Catalog Remote(string body)
    {
        if (Trust.Keys.PublicKey == "") return Parse(body);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var bytes = Convert.FromBase64String(root.GetProperty("payload").GetString()!);
        Trust.Verify(bytes, root.GetProperty("signature").GetString()!, Trust.Keys.PublicKey);
        return Data.Parse<Catalog>(System.Text.Encoding.UTF8.GetString(bytes)).Check();
    }
    public static Release? Latest(string body, bool preview)
    {
        using var doc = JsonDocument.Parse(body);
        List<Release> list = [];
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.GetProperty("draft").GetBoolean()) continue;
            var tag = r.GetProperty("tag_name").GetString()!;
            if (Sem.Read(tag) is not { } v) continue;
            var pre = r.GetProperty("prerelease").GetBoolean() || v.Pre.Length != 0;
            if (!preview && pre) continue;
            list.Add(new(r.GetProperty("id").GetInt64(), tag, r.GetProperty("name").GetString() ?? tag,
             r.GetProperty("body").GetString() ?? "", r.GetProperty("published_at").GetDateTimeOffset(), pre,
             r.GetProperty("assets").EnumerateArray().Select(a => new Asset(a.GetProperty("name").GetString()!, a.GetProperty("size").GetInt64(), a.GetProperty("browser_download_url").GetString()!, a.TryGetProperty("digest", out var hash) ? hash.GetString() ?? "" : "")).ToArray()));
        }
        if (list.Count == 0 && doc.RootElement.EnumerateArray().Any(r => !r.GetProperty("draft").GetBoolean() && Sem.Read(r.GetProperty("tag_name").GetString()) == null)) throw new InvalidDataException("version");
        return list.OrderByDescending(r => Sem.Read(r.Tag)).ThenByDescending(r => r.Date).FirstOrDefault();
    }
    public static string Key(Product p) => "release-cache/" + p.Id + ".json";
    public Task<Release?> Get(Product p, bool preview) => Fetch(Key(p), Api(p), s => Latest(s, preview));
}

