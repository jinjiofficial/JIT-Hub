using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hub;
var root = Directory.CreateTempSubdirectory("JitValidation-").FullName;
var store = new Store(root);
int passed = 0;
void Check(bool good, string label)
{
    if (!good) throw new Exception("FAIL " + label);
    Console.WriteLine($"PASS {++passed:D2} {label}");
}
void Reject(Action fn, string label)
{
    try { fn(); } catch { Check(true, label); return; }
    throw new Exception("Accepted: " + label);
}
async Task Refuse(Func<Task> fn, string label)
{
    try { await fn(); } catch { Check(true, label); return; }
    throw new Exception("Accepted: " + label);
}
try
{
    Check(Sem.Newer("v1.10.0", "1.9.0"), "SemVer numeric");
    Check(!Sem.Newer("1.0.0", "v1.0.0+test"), "build equality");
    Check(!Sem.Newer("1.0.0", "2.0.0"), "downgrade");
    Check(Sem.Newer("1.0.0-rc.11", "1.0.0-rc.2") && Sem.Newer("1.0.0", "1.0.0-alpha"), "prerelease precedence");
    Check(new[] { "v1.2", "one", "01.0.1", "1.1.1-03", "v1.0.0;", "1.2.3\n" }.All(x => Sem.Read(x) == null), "invalid versions");
    var sample = JsonSerializer.Serialize(new[] { "v1.0.0", "v2.0.0-beta", "v3.0.0", "v4.0.0", "bad" }.Select(tag => new { tag_name = tag, id = 1, name = "Test", body = "", published_at = DateTime.UtcNow, assets = Array.Empty<int>(), draft = tag == "v4.0.0", prerelease = tag == "v3.0.0" }));
    Check(CatalogClient.Latest(sample, false)?.Tag == "v1.0.0" && CatalogClient.Latest(sample, true)?.Tag == "v3.0.0", "channels / drafts");
    Check(CatalogClient.Latest("[]", true) == null, "deleted release");
    var body = File.ReadAllText("catalog/catalog.json");
    var cat = Data.Parse<Catalog>(body).Check(); Check(cat.Products.Count >= 6, "catalog schema");
    Reject(() => Data.Parse<Catalog>(body.Replace("jinjiofficial/", "untrusted/")).Check(), "repository allowlist");
    Reject(() => Data.Parse<Catalog>(body.Replace("\"products\":", "\"command\":\"bad\", \"products\":")), "unknown commands");
    store.Save("settings.json", new Settings { Language = "en", Motion = false }); store.Save("settings.json", new Settings { Theme = 2 });
    Check(store.Load("settings.json", new Settings()).Theme == 2 && !Directory.GetFiles(root, "*.tmp").Any(), "atomic replacement");
    var fake = new Handler(); using var http = new HttpClient(fake);
    var client = new CatalogClient(store, http);
    fake.On = _ => new(HttpStatusCode.OK) { Content = new StringContent(body), Headers = { ETag = new EntityTagHeaderValue("\"v1\"") } };
    await client.Fetch("cache", CatalogClient.Url, b => Data.Parse<Catalog>(b).Check());
    fake.On = req => new(req.Headers.IfNoneMatch.Single().Tag == "\"v1\"" ? HttpStatusCode.NotModified : HttpStatusCode.BadRequest);
    Check((await client.Fetch("cache", CatalogClient.Url, b => Data.Parse<Catalog>(b).Check())).Products.Count == cat.Products.Count, "ETag 304");
    fake.On = _ => new(HttpStatusCode.TooManyRequests);
    await Refuse(() => client.Get(cat.Products[0], false), "API rate limit");
    Check(client.Cached("cache", b => Data.Parse<Catalog>(b).Check()) != null, "offline cache");
    var product = cat.Products.Single(p => p.Id == "jit-notepad");
    var bytes = Encoding.ASCII.GetBytes("test-stream");
    var a = new Asset("JITNotepad.exe", bytes.Length, product.Web() + "/releases/download/v1.0.0/JITNotepad.exe", "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)));
    var r = new Release(1, "v1.0.0", "", "", DateTimeOffset.Now, false, [a]);
    Trust.Source(product, r, a);
    Reject(() => Trust.Source(product, r, a with { Url = "http://github.com/" }), "HTTPS");
    Reject(() => Trust.Source(product, r, a with { Url = a.Url + "?x" }), "URL scope");
    var engine = new Downloads(http);
    Task<string> Fetch() => engine.Fetch(product, r, a, root, null, default);
    fake.On = _ => new(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://example.org/") } };
    await Refuse(Fetch, "redirect origin");
    var part = Downloads.Partial(root, a);
    File.WriteAllBytes(part, bytes[..3]);
    fake.On = req =>
    {
        var n = (int)req.Headers.Range!.Ranges.Single().From!.Value;
        var content = new ByteArrayContent(bytes[n..]); content.Headers.ContentRange = new(n, bytes.Length - 1, bytes.Length);
        return new(HttpStatusCode.PartialContent) { Content = content };
    };
    Check(Trust.Hash(await Fetch()) == a.Digest, "resume 206");
    File.WriteAllBytes(part, bytes[..3]); fake.On = _ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
    Check(Trust.Hash(await Fetch()) == a.Digest, "restart on 200");
    await Trust.HashAsync(part, a, default);
    using var cancel = new CancellationTokenSource(); cancel.Cancel();
    await Refuse(() => engine.Fetch(product, r, a, root, null, cancel.Token), "cancel download");
    File.WriteAllText(part, "corruption!");
    await Refuse(() => Trust.HashAsync(part, a, default), "reject corrupt asset");
    Reject(() => Trust.Publisher(part), "Authenticode reject unsigned");
    using var rsa = RSA.Create(3072);
    var manifest = JsonSerializer.SerializeToUtf8Bytes(new Manifest(product.Repository, r.Tag, new() { { a.Name, a.Digest } }));
    string signature = Convert.ToBase64String(rsa.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
    var key = rsa.ExportSubjectPublicKeyInfoPem();
    Trust.Signed(manifest, signature, product, r, a, key); Check(true, "RSA-PSS valid");
    Reject(() => Trust.Signed(manifest, signature, product, r with { Tag = "v1.1.0" }, a, key), "manifest replay");
    manifest[1] ^= 1; Reject(() => Trust.Verify(manifest, signature, key), "signature tamper");
    foreach (var path in new[] { "../escape", "/absolute", "x:stream", "CON", "sub/../../out", "link", "double" })
    {
        string id = Guid.NewGuid().ToString("N"); var zip = store.At(id + ".zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) { var e = z.CreateEntry(path); if (path == "link") e.ExternalAttributes = unchecked((int)0xA0000000); if (path == "double") z.CreateEntry(path); }
        Reject(() => Trust.Extract(zip, store.At(id)), "ZIP " + path);
    }
    var manager = new Installation(store);
    var test = product with { Id = "jit-fixture", Name = "JIT Fixture", Executable = "DemoFixture.exe" };
    var exe = Environment.ProcessPath!;
    var build = Directory.GetParent(AppContext.BaseDirectory.TrimEnd('\\'))!.Parent!.Name;
    var next = Path.GetFullPath($"tests/Fixture/bin/{build}/net10.0-windows/win-x64/Fixture.exe");
    var stages = new List<Stage>();
    Task<Installed> Apply(string path, string version) => manager.ApplyVerified(test, r with { Tag = version }, a with { Digest = Trust.Hash(path) }, path, store.At("programs"), stages.Add, false);
    var old = await Apply(exe, Installation.VersionOf(exe));
    Check(manager.Find(test)?.Folder == old.Folder, "portable install / detection");
    await Refuse(() => Apply(exe, "2.0.0"), "version mismatch");
    Check(manager.Find(test)?.Folder == old.Folder && stages.Contains(Stage.RollingBack), "rollback after validation failure");
    var fresh = await Apply(next, "v1.0.1");
    Check(File.Exists(old.Exe) && manager.Find(test)?.Folder == fresh.Folder, "upgrade retains previous");
    await Refuse(() => Apply(exe, Installation.VersionOf(exe)), "install downgrade blocked");
    File.WriteAllText(Path.Combine(fresh.Folder, "user.txt"), "preserve");
    manager.Remove(test, fresh);
    Check(!File.Exists(fresh.Exe) && File.Exists(Path.Combine(fresh.Folder, "user.txt")) && manager.Find(test) == null, "uninstall preserves data");
    var current = Directory.CreateDirectory(store.At("app")).FullName;
    File.WriteAllText(Path.Combine(current, "version"), "old");
    void StageNew() { Directory.CreateDirectory(store.At("new")); File.WriteAllText(store.At("new/version"), "new"); }
    StageNew(); Reject(() => SelfUpdate.Swap(root, "new", () => throw new IOException()), "failed self-update");
    Check(File.ReadAllText(store.At("app/version")) == "old", "restore after failed launch");
    StageNew(); SelfUpdate.Swap(root, "new", () => { });
    Check(File.ReadAllText(store.At("app/version")) == "new", "self swap");
    Store.Write(store.At(".hub-pending"), "1"); SelfUpdate.Recover(root);
    Check(File.ReadAllText(store.At("app/version")) == "old", "power interruption recovery");
    if (args.Contains("--live"))
    {
        using var real = CatalogClient.Client(); var api = new CatalogClient(store, real);
        foreach (var p in cat.Products)
        {
            var release = await api.Get(p, false) ?? throw new Exception(p.Id); var asset = release.Match(p)!;
            Trust.Source(p, release, asset); Check(Trust.Pinned(p, release, asset), "GitHub " + p.Id + " " + release.Tag);
            if (p.Id == "jit-notepad")
            {
                var path = await new Downloads(real).Fetch(p, release, asset, root, null, default);
                await Trust.HashAsync(path, asset, default); Installation.Validate(path, release.Tag); Check(true, "live download and PE version");
            }
        }
    }
    Console.WriteLine($"Passed {passed} checks");
}
finally { Directory.Delete(root, true); }
class Handler : HttpMessageHandler
{
    public Func<HttpRequestMessage, HttpResponseMessage> On = null!;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.FromResult(On(request)); }
}
