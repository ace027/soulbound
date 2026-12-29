using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Soulbound.Accounts;

namespace Soulbound.Gates;

/// <summary>
/// The certificate of a gate on this machine. It is made at the first start and signed by nobody, so a game must have the public half of it, <see cref="Public"/>, to know that it talks to this gate.
/// A gate that others can reach needs a real one instead.
/// </summary>
public static class Certificate
{
    public const string Private = "gate.pfx", Public = GateLine.Public, RegionPass = "region.pass";

    public static X509Certificate2 In(string folder)
    {
        var path = Path.Combine(folder, Private);
        if (File.Exists(path)) { var kept = Load(File.ReadAllBytes(path)); if (kept.NotAfter > DateTime.Now.AddDays(1)) { Show(folder, kept); return kept; } kept.Dispose(); }
        Own(folder);
        using var made = New(); var bytes = made.Export(X509ContentType.Pfx);
        File.Delete(path); Hide(path, bytes);
        var fresh = Load(bytes); Show(folder, fresh); return fresh;
    }

    /// <summary>What a region shows to the gate, so that nobody else can say who stands where. The gate makes it at its first start, and a region on this machine reads it.</summary>
    public static byte[] Pass(string folder)
    {
        var path = Path.Combine(folder, RegionPass); if (File.Exists(path) && File.ReadAllBytes(path) is { Length: 64 } kept) return kept;
        Own(folder); var made = RandomNumberGenerator.GetBytes(64); File.Delete(path); Hide(path, made); return made;
    }

    private static void Own(string folder) { if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder); else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }

    /// <summary>On Linux nobody else on the machine may read it, from its first moment on. On Windows the folder already belongs to this user alone.</summary>
    private static void Hide(string path, byte[] bytes) { var how = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write }; if (!OperatingSystem.IsWindows()) how.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; using var file = new FileStream(path, how); file.Write(bytes); }

    /// <summary>One that is never written anywhere, for tests.</summary>
    public static X509Certificate2 Passing() { using var made = New(); return Load(made.Export(X509ContentType.Pfx)); }

    private static X509Certificate2 New()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); var ask = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder(); names.AddDnsName("localhost"); names.AddIpAddress(System.Net.IPAddress.Loopback); ask.CertificateExtensions.Add(names.Build());
        ask.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        return ask.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(2));
    }

    private static void Show(string folder, X509Certificate2 c) => File.WriteAllBytes(Path.Combine(folder, Public), c.RawData);
    private static X509Certificate2 Load(byte[] pfx) => X509CertificateLoader.LoadPkcs12(pfx, null, OperatingSystem.IsWindows() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet);
}
