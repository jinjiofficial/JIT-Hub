using System.Diagnostics;
namespace Hub;

public record Handoff(int Pid, Release Release, Asset Asset, string Manifest, string Signature);
public static class SelfUpdate
{
    public const string Agent = "JIT.Hub.Updater.exe", Client = "JIT.Hub.exe";
    public static void Schedule(string file, Release r, Asset a, byte[] manifest, string signature)
    {
        var root = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.FullName;
        if (Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)) != "app" || !Sem.Newer(r.Tag, Data.Version)) throw new IOException("path");
        var agent = Trust.Child(root, Agent); Trust.Publisher(agent);
        File.Copy(file, Trust.Child(root, ".hub-package"), true);
        new Store(root).Save(".hub-job", new Handoff(Environment.ProcessId, r, a, Convert.ToBase64String(manifest), signature));
        Process.Start(new ProcessStartInfo(agent) { ArgumentList = { "--apply" }, UseShellExecute = false });
    }
    public static void Recover(string root)
    {
        string PathOf(string s) => Trust.Child(root, s);
        var app = PathOf("app"); var old = PathOf(".hub-previous"); var marker = PathOf(".hub-pending");
        if (!File.Exists(marker)) return;
        if (Directory.Exists(old) && !File.Exists(PathOf(".hub-ready")))
        {
            if (Directory.Exists(app)) Directory.Move(app, PathOf(".hub-failed-" + Guid.NewGuid().ToString("N")));
            Directory.Move(old, app);
        }
        File.Delete(marker);
    }
    public static void Swap(string root, string next, Action check)
    {
        var current = Trust.Child(root, "app"); var old = Trust.Child(root, ".hub-previous");
        if (Directory.Exists(old)) Directory.Move(old, Trust.Child(root, ".hub-backup-" + Guid.NewGuid().ToString("N")));
        File.Delete(Trust.Child(root, ".hub-ready"));
        Store.Write(Trust.Child(root, ".hub-pending"), "1");
        try
        {
            Directory.Move(current, old); Directory.Move(Trust.Child(root, next), current);
            check();
            File.Delete(Trust.Child(root, ".hub-pending"));
        }
        catch { Recover(root); throw; }
    }
    public static void Run(string root, bool apply)
    {
        string At(string s) => Trust.Child(root, s);
        Trust.Normal(root);
        if (!apply) Recover(root);
        var exe = At("app/" + Client);
        Process Start(bool probe) => Process.Start(new ProcessStartInfo(exe, probe ? "--updated" : "") { UseShellExecute = false, WorkingDirectory = At("app") })!;
        if (!apply) { Start(false); return; }
        var job = Data.Parse<Handoff>(File.ReadAllText(At(".hub-job")));
        var p = Product.Self(); var a = job.Asset; var r = job.Release;
        Trust.Source(p, r, a);
        if (r.Match(p) != a || !Sem.Newer(r.Tag, Installation.VersionOf(exe))) throw new InvalidDataException("version");
        Trust.Signed(Convert.FromBase64String(job.Manifest), job.Signature, p, r, a, Trust.Keys.PublicKey);
        using (var package = File.OpenRead(At(".hub-package")))
        {
            if (Trust.Hash(At(".hub-package")) != a.Digest) throw new InvalidDataException("hash");
            var stage = ".hub-stage-" + Guid.NewGuid().ToString("N");
            Trust.Extract(At(".hub-package"), At(stage));
            var target = At(stage + "/app/" + Client); Trust.Publisher(target); Installation.Validate(target, r.Tag);
            try { using var parent = Process.GetProcessById(job.Pid); if (!parent.WaitForExit(30000)) throw new IOException("running"); } catch (ArgumentException) { }
            Swap(root, stage + "/app", () =>
            {
                Installation.Validate(exe, r.Tag);
                using var proc = Start(true);
                for (int i = 0; i < 300; i++)
                {
                    if (File.Exists(At(".hub-ready"))) return;
                    if (proc.HasExited) break;
                    Thread.Sleep(100);
                }
                if (!proc.HasExited) { proc.CloseMainWindow(); proc.WaitForExit(3000); }
                throw new IOException("startup");
            });
            Directory.Delete(At(stage), true);
        }
        File.Delete(At(".hub-job")); File.Delete(At(".hub-package"));
    }
}
