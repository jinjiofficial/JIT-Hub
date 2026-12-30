using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.IO.Compression;
namespace Hub;

public record Keys(string PublicKey, string CertificateSha256);
public record Manifest(string Repository, string Version, Dictionary<string, string> Files);
public static class Trust
{
    public static readonly Keys Keys = Data.Resource<Keys>("trust.json");
    static readonly Dictionary<string, string> Pins = Data.Resource<Dictionary<string, string>>("pins.json");
    public static bool Pinned(Product p, Release r, Asset a) => Pins.TryGetValue($"{p.Repository}/{r.Tag}/{a.Name}", out var hash) && hash == a.Digest;
    public static void Source(Product p, Release r, Asset a)
    {
        if (!Regex.IsMatch(p.Repository, @"^jinjiofficial/[A-Za-z0-9_-]+\z") || Sem.Read(r.Tag) == null || a.Size is <= 0 or > 2147483648 ||
          !Regex.IsMatch(a.Name, @"^[a-zA-Z0-9_-][a-zA-Z0-9._-]{0,120}\z") || !Regex.IsMatch(a.Digest, @"^sha256:[0-9a-f]{64}\z") ||
          a.Url != $"https://github.com/{p.Repository}/releases/download/{r.Tag}/{a.Name}") throw new InvalidDataException("source");
    }
    public static void Verify(byte[] bytes, string signature, string key)
    {
        using var rsa = RSA.Create(); rsa.ImportFromPem(key);
        if (rsa.KeySize < 3072 || !rsa.VerifyData(bytes, Convert.FromBase64String(signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pss)) throw new InvalidDataException("signature");
    }
    public static void Signed(byte[] bytes, string signature, Product p, Release r, Asset a, string key)
    {
        Verify(bytes, signature, key);
        var manifest = Data.Parse<Manifest>(System.Text.Encoding.UTF8.GetString(bytes));
        if (manifest.Repository != p.Repository || manifest.Version != r.Tag || manifest.Files.GetValueOrDefault(a.Name) != a.Digest) throw new InvalidDataException("signature");
    }
    public static string Hash(string file) { using var f = File.OpenRead(file); return "sha256:" + Convert.ToHexStringLower(SHA256.HashData(f)); }
    public static async Task HashAsync(string file, Asset a, CancellationToken token)
    {
        await using var f = File.OpenRead(file);
        if (f.Length != a.Size || "sha256:" + Convert.ToHexStringLower(await SHA256.HashDataAsync(f, token)) != a.Digest) throw new InvalidDataException("hash");
    }
    public static void Normal(string path)
    {
        if (!Path.IsPathFullyQualified(path) || Path.GetFullPath(path).StartsWith(@"\\") || path[2..].Contains(':')) throw new InvalidDataException("path");
        for (var d = new DirectoryInfo(Path.GetFullPath(path)); d != null; d = d.Parent)
        {
            if ((d.Exists || File.Exists(d.FullName)) && File.GetAttributes(d.FullName).HasFlag(FileAttributes.ReparsePoint) || d.LinkTarget != null) throw new InvalidDataException("path");
        }
    }
    public static string Child(string root, string name)
    {
        var path = Path.GetFullPath(Path.Combine(root, name));
        if (!path.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("path");
        Normal(path); return path;
    }
    public static void Extract(string file, string dest)
    {
        Normal(dest);
        if (Directory.Exists(dest)) throw new IOException("occupied");
        Directory.CreateDirectory(dest);
        using var z = ZipFile.OpenRead(file); long left = 3L * 1024 * 1024 * 1024;
        if (z.Entries.Count > 15000) throw new InvalidDataException("archive");
        foreach (var e in z.Entries)
        {
            var name = e.FullName.Replace('\\', '/');
            if (name.StartsWith('/') || name.TrimEnd('/').Split('/').Any(n => n is "" or "." or ".." || n.EndsWith('.') || n.EndsWith(' ') || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Regex.IsMatch(n, @"^(CON|NUL|PRN|AUX|COM\d|LPT\d)(\.|$)", RegexOptions.IgnoreCase)) ||
             (e.ExternalAttributes & 0x400) != 0 || ((e.ExternalAttributes >> 16) & 0xf000) == 0xa000 || (left -= e.Length) < 0) throw new InvalidDataException("archive");
            var path = Child(dest, name);
            if (name.EndsWith('/')) { Directory.CreateDirectory(path); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var source = e.Open(); using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            byte[] buffer = new byte[65536]; long size = 0; int n;
            while ((n = source.Read(buffer)) > 0) { if ((size += n) > e.Length) throw new InvalidDataException("archive"); target.Write(buffer, 0, n); }
            if (size != e.Length) throw new InvalidDataException("archive");
        }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    sealed class Info { public uint Size = (uint)Marshal.SizeOf<Info>(); public string Path = ""; public IntPtr File, Subject; }
    [StructLayout(LayoutKind.Sequential)]
    sealed class Verification { public uint Size = (uint)Marshal.SizeOf<Verification>(); public IntPtr Policy, Client; public uint UI = 2, Revocation = 1, Choice = 1; public IntPtr Info; public uint Action; public IntPtr State, Url; public uint Flags = 0x80, Context; public IntPtr Settings; }
    [DllImport("wintrust.dll", ExactSpelling = true)] static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, [In] Verification data);
    public static void Publisher(string file)
    {
        var g = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE"); var info = new Info { Path = file };
        var ptr = Marshal.AllocHGlobal(Marshal.SizeOf(info)); Marshal.StructureToPtr(info, ptr, false);
        try
        {
            if (WinVerifyTrust(new(-1), ref g, new() { Info = ptr }) != 0) throw new InvalidDataException("publisher");
#pragma warning disable SYSLIB0057 // Authenticode PE embedded signer, not a DER certificate file.
            using var cert = X509Certificate.CreateFromSignedFile(file);
#pragma warning restore SYSLIB0057
            if (!cert.GetCertHashString(HashAlgorithmName.SHA256).Equals(Keys.CertificateSha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("publisher");
        }
        finally { Marshal.DestroyStructure<Info>(ptr); Marshal.FreeHGlobal(ptr); }
    }
}


