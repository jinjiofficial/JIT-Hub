using System.Net;
using System.Net.Http.Headers;
namespace Hub;

public record Meter(long Bytes, long Total, double Speed);
public sealed class Downloads(HttpClient http)
{
    async Task<HttpResponseMessage> Request(Uri url, long offset, CancellationToken token)
    {
        for (int i = 0; i < 4; i++)
        {
            if (url.Scheme != "https" || !url.IsDefaultPort || url.UserInfo != "" || url.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com")) throw new InvalidDataException("source");
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if ((int)response.StatusCode is < 300 or >= 400) return response;
            using (response) url = response.Headers.Location ?? throw new InvalidDataException("source");
        }
        throw new InvalidDataException("source");
    }
    public static string Partial(string root, Asset a) => Trust.Child(root, ".jit-" + a.Digest[7..] + ".part");
    public async Task<string> Fetch(Product p, Release r, Asset a, string root, IProgress<Meter>? progress, CancellationToken token)
    {
        Trust.Source(p, r, a); Trust.Normal(root); Directory.CreateDirectory(root);
        var part = Partial(root, a); long offset = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (offset >= a.Size) { File.Delete(part); offset = 0; }
        using var response = await Request(new(a.Url), offset, token);
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && offset > 0) { File.Delete(part); return await Fetch(p, r, a, root, progress, token); }
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == HttpStatusCode.OK) offset = 0;
        else if (response.StatusCode != HttpStatusCode.PartialContent || response.Content.Headers.ContentRange?.From != offset || response.Content.Headers.ContentRange.Length != a.Size) throw new InvalidDataException("range");
        var clock = System.Diagnostics.Stopwatch.StartNew(); long last = 0, n = offset;
        await using (var input = await response.Content.ReadAsStreamAsync(token))
        await using (var output = new FileStream(part, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
        {
            byte[] block = new byte[131072]; int count;
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            while (true)
            {
                stop.CancelAfter(30000); count = await input.ReadAsync(block, stop.Token); if (count == 0) break;
                if ((n += count) > a.Size) throw new InvalidDataException("hash");
                await output.WriteAsync(block.AsMemory(0, count), token);
                if (clock.ElapsedMilliseconds - last >= 180 || n == a.Size) { last = clock.ElapsedMilliseconds; progress?.Report(new(n, a.Size, (n - offset) / Math.Max(.001, clock.Elapsed.TotalSeconds))); }
            }
        }
        if (n != a.Size) throw new IOException("incomplete");
        return part;
    }
    public async Task<(byte[] bytes, string signature)> Proof(Product p, Release r, Asset a, string root, CancellationToken ct)
    {
        async Task<byte[]> Read(string name)
        {
            var f = r.Assets.Single(x => x.Name == name && x.Size < 131072);
            var path = await Fetch(p, r, f, root, null, ct);
            try { await Trust.HashAsync(path, f, ct); return await File.ReadAllBytesAsync(path, ct); } finally { File.Delete(path); }
        }
        var bytes = await Read("manifest.json"); var sig = System.Text.Encoding.UTF8.GetString(await Read("manifest.sig"));
        Trust.Signed(bytes, sig, p, r, a, Trust.Keys.PublicKey); return (bytes, sig);
    }
    public static void Mark(string file) => File.WriteAllText(file + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
    public static string Export(string part, string root, Asset asset)
    {
        var dest = Trust.Child(root, asset.Name);
        if (File.Exists(dest) && Trust.Hash(dest) == asset.Digest) { File.Delete(part); return dest; }
        Mark(part); File.Move(part, dest); return dest;
    }
}
