using System.IO;
using System.Diagnostics;
using System.Windows.Threading;
using Microsoft.Win32;
namespace Hub;

public class Item(Product product)
{
    public Product P => product;
    public Installed? Local;
    public Release? Remote;
    public bool Fresh;
    public Asset? Asset => Remote?.Match(P);
    public bool Update => Fresh && Local != null && Sem.Newer(Remote?.Tag, Local.Version);
    public bool Reviewed => Remote != null && Asset != null && Trust.Pinned(P, Remote, Asset);
    public Stage Status => !Fresh ? Stage.Idle : Update ? Stage.UpdateAvailable : Stage.Completed;
    public bool Installable => Fresh && P.Compatible() && P.Can(Local == null ? "install" : "update") && (Local == null || Update && (Local.Managed || P.DistributionType == "installer")) &&
    (Trust.Keys.PublicKey != "" || Reviewed && P.DistributionType is "portable" or "font");
}
public class Job(Item item, bool download, bool automatic)
{
    public readonly Item Item = item;
    public readonly Release Release = item.Remote!;
    public readonly Asset Asset = item.Asset!;
    public bool Download = download, Automatic = automatic;
    public Stage State = Stage.Queued;
    public string? Error, Output;
    public Meter? Meter;
    public CancellationTokenSource Stop = new();
    public bool InFlight;
    public bool Busy => State is Stage.Installing or Stage.Validating or Stage.Verifying or Stage.Downloading or Stage.AwaitingConfirmation;
    public bool Active => Busy || State is Stage.Queued or Stage.Paused;
}
public sealed class HubViewModel
{
    readonly Store store;
    public readonly Settings S;
    readonly CatalogClient client;
    readonly Downloads downloads;
    readonly Installation manager;
    public List<Item> Items = [];
    public List<Job> Jobs = [];
    public Item Self = new(Product.Self()) { Local = new("jit-hub", Data.Version, AppContext.BaseDirectory, Environment.ProcessPath!, DateTimeOffset.Now, true) };
    public List<History> History;
    public event Action? Changed, Quit;
    public event Action<Job>? Progress;
    public event Action<string>? Notice;
    public Func<Job, bool> Confirm = _ => false;
    public bool Checking, Online, Offline, Running;
    readonly Catalog bundled;
    public string? Issue;
    public int Pending => Items.Count(i => i.Update);
    public string Logs => Directory.CreateDirectory(store.At("logs")).FullName;
    public HubViewModel(string root, bool offline = false)
    {
        store = new(root); Offline = offline; S = store.Load("settings.json", new Settings()); History = store.Load("update-history.json", new List<History>());
        manager = new(store); var http = CatalogClient.Client(); client = new(store, http); downloads = new(http);
        bundled = Data.Parse<Catalog>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json"))).Check();
        var cat = client.Cached("catalog-cache.json", CatalogClient.Remote) ?? bundled;
        cat = Restrict(cat);
        Items = cat.Products.Where(p => p.Enabled).Select(p => new Item(p) { Remote = client.Cached(CatalogClient.Key(p), b => CatalogClient.Latest(b, S.Preview)) }).ToList();
    }
    Catalog Restrict(Catalog input)
    {
        if (Trust.Keys.PublicKey != "") return input;
        // No unsigned remote catalog may redefine a local executable or install handler.
        var safe = input.Products.Select(p =>
        {
            var known = bundled.Products.SingleOrDefault(x => x.Repository == p.Repository);
            if (known == null) return p with { DistributionType = "documentation", Executable = "", Actions = ["docs"], AssetPattern = "" };
            return known with { Enabled = p.Enabled, Description = p.Description };
        }).ToList();
        return input with { Products = safe };
    }
    static string? ReadFontVersion(string folder)
    {
        try
        {
            var f = Directory.EnumerateFiles(folder, "*JIT*Sans*.ttf").First();
            var font = new System.Windows.Media.GlyphTypeface(new Uri(f));
            var text = font.VersionStrings.Values.First();
            var m = System.Text.RegularExpressions.Regex.Match(text, @"JIT Sans (\d+\.\d+\.\d+)");
            return m.Success ? m.Groups[1].Value : null;
        }
        catch { return null; }
    }
    public void Save() => store.Save("settings.json", S);
    public void StartWithWindows(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (on) key.SetValue("JIT HUB", "\"" + Environment.ProcessPath + "\""); else key.DeleteValue("JIT HUB", false);
        S.Startup = on; Save();
    }
    public async Task Refresh()
    {
        if (Checking || Running || Jobs.Any(j => j.Active)) return;
        Checking = true; Issue = null; Online = false;
        foreach (var i in Items.Append(Self)) i.Fresh = false;
        Changed?.Invoke();
        try
        {
            if (!Offline)
            {
                try
                {
                    var cat = await client.Fetch("catalog-cache.json", CatalogClient.Url, CatalogClient.Remote);
                    var latest = Restrict(cat).Products.Where(p => p.Enabled).Select(p => new Item(p) { Remote = Items.FirstOrDefault(i => i.P.Repository == p.Repository)?.Remote }).ToList();
                    foreach (var old in Items.Where(x => x.Local != null && latest.All(y => y.P.Id != x.P.Id))) latest.Add(old);
                    Items = latest; Online = true;
                }
                catch (Exception ex) { Issue = Reason(ex); store.Log("catalog", ex); }
            }
            await Task.Run(() => { foreach (var i in Items) i.Local = manager.Find(i.P); });
            foreach (var i in Items.Where(i => i.Local is { Version: "Unknown" } && i.P.DistributionType == "font"))
            {
                var v = ReadFontVersion(i.Local!.Folder); if (v != null) i.Local = i.Local with { Version = v };
            }
            if (!Offline)
            {
                using var limit = new SemaphoreSlim(3);
                await Task.WhenAll(Items.Append(Self).Select(async i =>
                {
                    await limit.WaitAsync();
                    if (Issue == "rate") { limit.Release(); return; }
                    try
                    {
                        var r = await client.Get(i.P, S.Preview);
                        _ = r?.Match(i.P); i.Remote = r; i.Fresh = true;
                    }
                    catch (Exception ex) { Online = false; Issue = Reason(ex); store.Log("releases", ex); }
                    finally { limit.Release(); }
                }));
            }
        }
        finally { Checking = false; Changed?.Invoke(); }
        if (Pending > 0 && S.Notify) Notice?.Invoke("updatesFound");
        if (S.Auto && Online && Trust.Keys.PublicKey != "") foreach (var i in Items.Where(i => i.Update && i.Installable && i.P.DistributionType != "installer" && S.Automatic.Contains(i.P.Id) && i.Asset != null)) Queue(i, false, true);
    }
    public static string Reason(Exception ex) => ex.Message switch
    {
        "path" or "source" or "publisher" or "hash" or "archive" or "signature" or "rate" or "version" or "running" or "installer" or "occupied" or "font" or "range" or "unsupported" or "missing" => ex.Message,
        _ => ex is System.Net.Http.HttpRequestException or TaskCanceledException ? "network" : ex is UnauthorizedAccessException ? "denied" : "failure"
    };
    public Task Launch(Item i) => Task.Run(() => Installation.Launch(i.P, i.Local!));
    public async Task Remove(Item i)
    {
        if (Running || Checking || Jobs.Any(j => j.Active)) throw new IOException("running");
        Running = true;
        try
        {
            await Task.Run(() => manager.Remove(i.P, i.Local!));
            i.Local = await Task.Run(() => manager.Find(i.P));
        }
        finally { Running = false; Changed?.Invoke(); _ = Pump(); }
    }
    public void Clear()
    {
        if (Jobs.Any(j => j.Active)) return;
        if (Directory.Exists(S.Downloads)) foreach (var f in Directory.EnumerateFiles(S.Downloads, ".jit-*.part"))
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), @"^\.jit-[0-9a-f]{64}\.part$")) { Trust.Normal(f); File.Delete(f); }
        }
    }
    public void Queue(Item item, bool export = false, bool automatic = false)
    {
        if (!item.Fresh || item.Asset == null || (!export && !item.Installable) || Jobs.Any(j => j.Item.P.Id == item.P.Id && j.Active)) return;
        Jobs.Insert(0, new(item, export, automatic)); _ = Pump();
    }
    public void Pause(Job j, bool cancel)
    {
        j.State = cancel ? Stage.Cancelled : Stage.Paused; j.Stop.Cancel(); Changed?.Invoke();
    }
    public void Resume(Job j) { if (j.InFlight) { _ = Later(j); return; } j.Stop = new(); j.State = Stage.Queued; j.Error = null; _ = Pump(); }
    async Task Later(Job j) { await Task.Delay(300); if (j.State == Stage.Paused) Resume(j); }
    async Task Pump()
    {
        Changed?.Invoke(); if (Running) return; Running = true;
        try
        {
            while (Jobs.LastOrDefault(x => x.State == Stage.Queued) is { } j)
            {
                j.InFlight = true; var i = j.Item; var p = i.P; var r = j.Release; var a = j.Asset; var token = j.Stop.Token; var from = i.Local?.Version ?? "—";
                var root = S.Downloads;
                var context = Dispatcher.CurrentDispatcher;
                void Move(Stage stage) { context.Invoke(() => { j.State = stage; Changed?.Invoke(); }); }
                try
                {
                    Move(Stage.Downloading);
                    var meter = new Progress<Meter>(m => { j.Meter = m; Progress?.Invoke(j); });
                    var part = await Task.Run(() => downloads.Fetch(p, r, a, root, meter, token), token);
                    token.ThrowIfCancellationRequested(); Move(Stage.Verifying);
                    try { await Task.Run(() => Trust.HashAsync(part, a, token)); } catch { File.Delete(part); throw; }
                    if (j.Download)
                    {
                        j.Output = await Task.Run(() => Downloads.Export(part, root, a)); Move(Stage.Completed);
                    }
                    else
                    {
                        bool signed = Trust.Keys.PublicKey != "";
                        (byte[] bytes, string signature) proof = default;
                        if (signed) proof = await downloads.Proof(p, r, a, root, token);
                        else if (!Trust.Pinned(p, r, a) || p.DistributionType == "installer" || p.Repository == Data.Repo || j.Automatic) throw new InvalidDataException("signature");
                        if (!j.Automatic) { Move(Stage.AwaitingConfirmation); if (!Confirm(j)) { Move(Stage.Cancelled); continue; } }
                        if (p.Repository == Data.Repo)
                        {
                            await Task.Run(() => SelfUpdate.Schedule(part, r, a, proof.bytes!, proof.signature!)); j.State = Stage.Installing; Quit?.Invoke(); return;
                        }
                        var file = part;
                        if (p.DistributionType == "installer") file = await Task.Run(() => Downloads.Export(part, root, a));
                        i.Local = await Task.Run(() => manager.Apply(p, r, a, file, S.Install, Move, signed));
                        j.Output = i.Local.Folder; Move(Stage.Completed);
                        if (file == part) try { File.Delete(part); } catch (IOException e) { store.Log("cleanup", e); }
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { if (j.State != Stage.Paused) j.State = Stage.Cancelled; }
                catch (Exception ex) { j.Error = Reason(ex); store.Log("transfer", ex); j.State = j.State is Stage.Installing or Stage.Validating ? Stage.RecoveryRequired : Stage.Failed; }
                finally
                {
                    j.InFlight = false;
                    if (j.State is not (Stage.Paused or Stage.Installing))
                    {
                        History.Insert(0, new(p.Name, from, r.Tag, DateTimeOffset.Now, j.State, j.Error));
                        History = History.Take(150).ToList(); store.Save("update-history.json", History);
                    }
                    Changed?.Invoke();
                }
            }
        }
        catch (Exception ex) { store.Log("queue", ex); Notice?.Invoke(Reason(ex)); }
        finally { Running = false; Changed?.Invoke(); }
    }
}


