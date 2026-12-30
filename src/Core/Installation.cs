using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Hub;

public sealed class Installation(Store store)
{
    const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    const string Record = "installed-products.json";
    public static string VersionOf(string exe)
    {
        var s = FileVersionInfo.GetVersionInfo(exe).ProductVersion?.Trim();
        return Sem.Read(s) != null ? s!.Split('+')[0] : "Unknown";
    }
    public Dictionary<string, Installed> Saved() => store.Load(Record, new Dictionary<string, Installed>());
    public Installed? Find(Product p)
    {
        try
        {
            var record = Saved().GetValueOrDefault(p.Id);
            if (record != null && record.Managed && Directory.Exists(record.Folder))
            {
                Trust.Normal(record.Folder);
                if (p.DistributionType == "font" && record.Hashes?.Count > 0 && record.Hashes.All(k => Fonts.Has(k.Key, k.Value))) return record;
                if (record.Exe != "" && File.Exists(record.Exe) && Path.GetFileName(record.Exe) == p.Executable)
                {
                    Trust.Normal(record.Exe); var version = VersionOf(record.Exe);
                    return record with { Version = version };
                }
            }
            if (p.DistributionType == "font") return Fonts.External(p);
            if (p.Executable == "") return null;
            var dirs = new List<string> { Path.Combine(Data.Local, "Programs", p.Name), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), p.Name) };
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using var key = hive.OpenSubKey(Uninstall); if (key == null) continue;
                foreach (var id in key.GetSubKeyNames())
                {
                    using var sub = key.OpenSubKey(id);
                    if (sub?.GetValue("DisplayName") is string display && (display == p.Name || display.StartsWith(p.Name + " version ") || display.StartsWith(p.Name + " 버전 ")) && sub.GetValue("Publisher") as string == "JIT STUDIO" && sub.GetValue("InstallLocation") is string loc && Path.IsPathFullyQualified(loc)) dirs.Add(loc);
                }
            }
            foreach (var dir in dirs)
            {
                var file = Trust.Child(dir, p.Executable);
                if (File.Exists(file)) return new(p.Id, VersionOf(file), dir, file, File.GetCreationTimeUtc(file), false);
            }
        }
        catch (Exception ex) { store.Log("detection", ex); }
        return null;
    }
    public static void Closed(Product p)
    {
        if (p.Executable.Length == 0) return;
        foreach (var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(p.Executable))) { proc.Dispose(); throw new IOException("running"); }
    }
    public static void Open(string path)
    {
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    public static void Launch(Product p, Installed item)
    {
        Trust.Normal(item.Exe);
        if (!p.Can("launch") || !File.Exists(item.Exe) || p.Executable != Path.GetFileName(item.Exe)) throw new IOException("missing");
        if (item.Managed)
        {
            if (item.Hashes == null || !item.Hashes.ContainsKey(Path.GetRelativePath(item.Folder, item.Exe))) throw new InvalidDataException("hash");
            foreach (var (rel, digest) in item.Hashes)
            {
                var path = Trust.Child(item.Folder, rel);
                if (!File.Exists(path) || Trust.Hash(path) != digest) throw new InvalidDataException("hash");
            }
        }
        Process.Start(new ProcessStartInfo(item.Exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(item.Exe)! });
    }
    public static void Validate(string exe, string version)
    {
        if (!File.Exists(exe) || Sem.Read(VersionOf(exe)) is not { } current || current.CompareTo(Sem.Read(version)) != 0) throw new InvalidDataException("version");
    }
    public async Task<Installed> Apply(Product p, Release release, Asset asset, string file, string install, Action<Stage> state, bool signed)
    {
        Trust.Source(p, release, asset);
        if (!signed && !Trust.Pinned(p, release, asset)) throw new InvalidDataException("signature");
        return await ApplyVerified(p, release, asset, file, install, state, signed);
    }
    internal async Task<Installed> ApplyVerified(Product p, Release release, Asset asset, string file, string install, Action<Stage> state, bool signed)
    {
        var all = Saved(); var old = Find(p);
        if (old != null && (!Sem.Newer(release.Tag, old.Version) || !old.Managed && p.DistributionType != "installer")) throw new InvalidOperationException("version");
        if (!p.Compatible() || !p.Can(old == null ? "install" : "update")) throw new InvalidOperationException("unsupported");
        Closed(p);
        using var guard = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (Trust.Hash(file) != asset.Digest) throw new InvalidDataException("hash");
        state(Stage.Installing);
        if (p.DistributionType == "installer")
        {
            if (!signed) throw new InvalidDataException("publisher");
            Trust.Publisher(file);
            using var proc = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }) ?? throw new IOException("installer");
            await proc.WaitForExitAsync(); state(Stage.Validating);
            if (proc.ExitCode != 0 || Find(p) is not { } found) throw new IOException("installer");
            Validate(found.Exe, release.Tag); all[p.Id] = found; store.Save(Record, all); return found;
        }
        if (p.DistributionType is not ("font" or "portable")) throw new InvalidOperationException("unsupported");
        var parent = Trust.Child(install, p.Id); Directory.CreateDirectory(parent);
        var stage = Trust.Child(parent, "stage-" + Guid.NewGuid().ToString("N"));
        var dest = Trust.Child(parent, release.Tag + "-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            if (asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) Trust.Extract(file, stage);
            else { Directory.CreateDirectory(stage); File.Copy(file, Trust.Child(stage, p.Executable)); }
            Installed result;
            if (p.DistributionType == "font")
            {
                var files = Directory.GetFiles(stage, "*.ttf", SearchOption.AllDirectories);
                state(Stage.Validating); result = Fonts.Install(p, files, release.Tag, old);
            }
            else
            {
                var exe = Directory.GetFiles(stage, p.Executable, SearchOption.AllDirectories).Single();
                var relative = Path.GetRelativePath(stage, exe);
                Validate(exe, release.Tag);
                if (signed) Trust.Publisher(exe);
                foreach (var binary in Directory.GetFiles(stage, "*.exe", SearchOption.AllDirectories)) Downloads.Mark(binary);
                var hashes = Directory.GetFiles(stage, "*", SearchOption.AllDirectories).ToDictionary(x => Path.GetRelativePath(stage, x), Trust.Hash);
                if (old != null && p.Id == "jit-notepad")
                {
                    var ini = Trust.Child(Path.GetDirectoryName(old.Exe)!, "JITNotepad.ini");
                    if (File.Exists(ini)) File.Copy(ini, Path.ChangeExtension(exe, ".ini"), false);
                }
                Directory.Move(stage, dest); state(Stage.Validating);
                result = new(p.Id, release.Tag, dest, Trust.Child(dest, relative), DateTimeOffset.Now, true, hashes);
                Validate(result.Exe, release.Tag);
            }
            if (old != null) store.Save("recovery/" + p.Id + ".json", old);
            all[p.Id] = result; store.Save(Record, all);
            return result;
        }
        catch { state(Stage.RollingBack); throw; }
        finally { if (Directory.Exists(stage)) try { Directory.Delete(stage, true); } catch (IOException ex) { store.Log("cleanup", ex); } }
    }
    public void Remove(Product p, Installed item)
    {
        if (!p.Can("remove")) throw new InvalidOperationException("unsupported");
        if (!item.Managed) { Open("ms-settings:appsfeatures"); return; }
        Closed(p);
        var saved = Saved(); var x = saved[p.Id]; if (x.Folder != item.Folder || x.Hashes == null) throw new IOException("path");
        Trust.Normal(x.Folder);
        if (p.DistributionType == "font") Fonts.Remove(x);
        else
        {
            if (Directory.GetParent(x.Folder)?.Name != p.Id) throw new IOException("path");
            foreach (var (name, hash) in x.Hashes)
            {
                var path = Trust.Child(x.Folder, name);
                if (File.Exists(path) && Trust.Hash(path) == hash) File.Delete(path);
            }
            if (!Directory.EnumerateFileSystemEntries(x.Folder).Any()) Directory.Delete(x.Folder);
        }
        saved.Remove(p.Id); store.Save(Record, saved);
    }
}
static class Fonts
{
    const string Key = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";
    static string Folder => Path.Combine(Data.Local, @"Microsoft\Windows\Fonts");
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceW(string file);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool RemoveFontResourceW(string file);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    static void Change() => SendMessageTimeoutW(new(65535), 29, 0, 0, 2, 200, out _);
    public static bool Has(string name, string hash)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(name) is string path && Path.GetDirectoryName(path) == Folder && File.Exists(path) && Trust.Hash(path) == hash;
    }
    public static Installed? External(Product p)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        if (key != null) foreach (var name in key.GetValueNames().Where(x => x.StartsWith("JIT Sans", StringComparison.OrdinalIgnoreCase)))
        {
            if (key.GetValue(name) is string path && File.Exists(path) && Path.GetDirectoryName(path) == Folder) return new(p.Id, "Unknown", Folder, "", File.GetCreationTimeUtc(path), false);
        }
        return null;
    }
    public static Installed Install(Product p, string[] files, string tag, Installed? old)
    {
        string[] weights = ["Regular", "Light", "Medium", "SemiBold", "Bold", "Black"];
        if (p.Id != "jit-sans" || files.Length != weights.Length) throw new InvalidDataException("font");
        Trust.Normal(Folder); Directory.CreateDirectory(Folder);
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        var values = new Dictionary<string, string>(); var previous = new Dictionary<string, string?>();
        try
        {
            foreach (var weight in weights)
            {
                var src = files.Single(x => Path.GetFileName(x) == "JITSans-" + weight + ".ttf");
                using (var f = File.OpenRead(src)) { if (f.ReadByte() != 0 || f.ReadByte() != 1 || f.ReadByte() != 0 || f.ReadByte() != 0) throw new InvalidDataException("font"); }
                var name = "JIT Sans " + weight + " (TrueType)";
                if (key.GetValue(name) != null && (old?.Hashes == null || !Has(name, old.Hashes[name]))) throw new IOException("occupied");
                var dest = Trust.Child(Folder, "JIT-Hub-" + Guid.NewGuid().ToString("N") + "-" + weight + ".ttf");
                File.Copy(src, dest); previous[name] = key.GetValue(name) as string;
                key.SetValue(name, dest); values[name] = Trust.Hash(src);
                if (AddFontResourceW(dest) == 0 || !Has(name, values[name])) throw new IOException("font");
            }
            foreach (var path in previous.Values.OfType<string>()) RemoveFontResourceW(path);
            Change(); return new(p.Id, tag, Folder, "", DateTimeOffset.Now, true, values);
        }
        catch
        {
            foreach (var (name, path) in previous)
            {
                if (key.GetValue(name) is string current) { RemoveFontResourceW(current); if (current != path) File.Delete(current); }
                if (path == null) key.DeleteValue(name, false); else key.SetValue(name, path);
            }
            throw;
        }
    }
    public static void Remove(Installed x)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key, true)!;
        foreach (var (name, hash) in x.Hashes!)
        {
            if (!Has(name, hash) || key.GetValue(name) is not string file || !Path.GetFileName(file).StartsWith("JIT-Hub-")) throw new InvalidDataException("font");
            RemoveFontResourceW(file); File.Delete(file); key.DeleteValue(name);
        }
        Change();
    }
}

