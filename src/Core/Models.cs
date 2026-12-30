using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Numerics;

namespace Hub;

public static class Data
{
    public static JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };
    public static T Parse<T>(string text) => JsonSerializer.Deserialize<T>(text, Json) ?? throw new InvalidDataException();
    public static T Resource<T>(string name)
    {
        var a = typeof(Data).Assembly;
        using var r = new StreamReader(a.GetManifestResourceStream(a.GetManifestResourceNames().Single(f => f.EndsWith(name)))!);
        return Parse<T>(r.ReadToEnd());
    }
    public static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static string Base => Path.Combine(Local, "JIT STUDIO", "JIT HUB");
    public const string Version = "1.0.0-validation.1", Studio = "https://jinjiofficial.github.io/jit-studio-site/", Repo = "jinjiofficial/JIT-Hub";
}
public record Settings
{
    public string Language { get; set; } = "ko";
    public int Theme { get; set; } = 0;
    public int Accent { get; set; }
    public bool Motion { get; set; } = true;
    public bool Auto { get; set; }
    public bool Notify { get; set; } = true;
    public bool Preview { get; set; }
    public bool Startup { get; set; }
    public int Interval { get; set; } = 24;
    public List<string> Automatic { get; set; } = [];
    public string Install { get; set; } = Path.Combine(Data.Local, "Programs", "JIT STUDIO");
    public string Downloads { get; set; } = Path.Combine(Data.Base, "downloads");
}
public record Product(string Id, string Name, Dictionary<string, string> Description, string Category, string Repository,
 string DistributionType, string AssetPattern, string Executable, string Icon, bool Enabled, string[] Platforms, string[] Actions, string License)
{
    public bool Can(string action) => Actions.Contains(action);
    public string Web() => "https://github.com/" + Repository;
    public bool Compatible() => !Platforms.Contains("windows-11-x64") || OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
    public static Product Self() => new("jit-hub", "JIT HUB", new(), "applications", Data.Repo, "portable", "JIT-HUB-Portable-x64.zip", "JIT.Hub.exe", "home", true, ["windows-x64"], ["update"], "");
}
public record Catalog(int SchemaVersion, string Publisher, List<Product> Products)
{
    public Catalog Check()
    {
        if (SchemaVersion != 1 || Publisher != "JIT STUDIO" || Products.Count is < 1 or > 128 || Products.DistinctBy(x => x.Id).Count() != Products.Count) throw new InvalidDataException("catalog");
        foreach (var p in Products)
        {
            if (!Regex.IsMatch(p.Id, @"^jit-[a-z0-9-]{1,48}\z") || p.Id == "jit-hub" || !Regex.IsMatch(p.Repository, @"^jinjiofficial/[A-Za-z0-9_-]{1,64}\z") ||
              !p.Id.Equals(p.Repository.Split('/')[1], StringComparison.OrdinalIgnoreCase) ||
              !Regex.IsMatch(p.AssetPattern, @"^[\w.*-]{0,100}\z") || !Regex.IsMatch(p.Executable, @"^(?:[A-Za-z0-9_-][A-Za-z0-9._-]*\.exe)?\z") ||
              p.DistributionType is not ("installer" or "portable" or "font" or "archive" or "library" or "documentation" or "external") ||
              (p.DistributionType is "installer" or "portable") != (p.Executable != "") ||
              p.Actions.Any(x => x is not ("launch" or "update" or "remove" or "download" or "install" or "docs")) ||
              p.Description["ko"].Length > 300 || p.Description["en"].Length > 300 || !Regex.IsMatch(p.Name, @"^[\w .-]{1,64}\z") || p.Name is "." or ".." || p.Platforms.Length < 1 || p.Icon.Length > 32 || p.Category.Length > 32 || p.License.Length > 80)
                throw new InvalidDataException("catalog");
        }
        return this;
    }
}
public record Asset(string Name, long Size, string Url, string Digest);
public record Release(long Id, string Tag, string Name, string Notes, DateTimeOffset Date, bool Preview, Asset[] Assets)
{
    public Asset? Match(Product p) => Assets.SingleOrDefault(a => p.AssetPattern != "" && System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(p.AssetPattern, a.Name, false));
}
public record Installed(string Id, string Version, string Folder, string Exe, DateTimeOffset Date, bool Managed, Dictionary<string, string>? Hashes = null);
public record History(string Name, string From, string To, DateTimeOffset Date, Stage State, string? Error);
public enum Stage { Idle, Checking, UpdateAvailable, Queued, Downloading, Paused, Verifying, AwaitingConfirmation, Installing, Validating, Completed, Failed, Cancelled, RollingBack, RecoveryRequired }
public sealed record Sem(BigInteger Major, BigInteger Minor, BigInteger Patch, string[] Pre) : IComparable<Sem>
{
    public static Sem? Read(string? v)
    {
        if (v == null || v.Length > 128) return null;
        var m = Regex.Match(v, @"^[vV]?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z", RegexOptions.ECMAScript);
        if (!m.Success) return null;
        string[] pre = m.Groups[4].Value.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (pre.Any(s => s.Length > 1 && s[0] == '0' && s.All(char.IsDigit))) return null;
        return new(BigInteger.Parse(m.Groups[1].Value), BigInteger.Parse(m.Groups[2].Value), BigInteger.Parse(m.Groups[3].Value), pre);
    }
    public int CompareTo(Sem? other)
    {
        if (other == null) return 1;
        int d = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (d != 0) return d;
        if (Pre.Length == 0 || other.Pre.Length == 0) return other.Pre.Length.CompareTo(Pre.Length);
        foreach (var (a, b) in Pre.Zip(other.Pre))
        {
            var x = BigInteger.TryParse(a, System.Globalization.NumberStyles.None, null, out var i);
            var y = BigInteger.TryParse(b, System.Globalization.NumberStyles.None, null, out var j);
            d = x && y ? i.CompareTo(j) : x ? -1 : y ? 1 : string.CompareOrdinal(a, b);
            if (d != 0) return d;
        }
        return Pre.Length.CompareTo(other.Pre.Length);
    }
    public static bool Newer(string? next, string? old) => Read(old) is { } o && Read(next)?.CompareTo(o) > 0;
}
