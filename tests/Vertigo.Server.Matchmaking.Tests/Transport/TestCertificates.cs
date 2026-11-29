using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

internal sealed class TestCertificates : IDisposable
{
    internal const string Valid = "valid";
    internal const string WrongName = "wrong-name";
    internal const string CommonNameOnly = "common-name-only";
    internal const string Expired = "expired";
    internal const string Future = "future";
    internal const string WrongUsage = "wrong-usage";
    private readonly DirectoryInfo _directory;

    internal TestCertificates(string certificateCase = Valid)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        using X509Certificate2 authority = CreateAuthority(now);
        ServerCertificate = CreateServerCertificate(authority, now, certificateCase);
        _directory = Directory.CreateTempSubdirectory("vertigo-tls-");
        RootPath = Path.Combine(_directory.FullName, "vertigo-ca.crt");
        File.WriteAllText(RootPath, authority.ExportCertificatePem());
    }

    internal X509Certificate2 ServerCertificate { get; }
    internal string RootPath { get; }

    internal string SavePfx(string password, bool includePrivateKey = true)
    {
        string file = Path.Combine(_directory.FullName, "vertigo-server.pfx");
        if (includePrivateKey)
        {
            File.WriteAllBytes(file, ServerCertificate.Export(X509ContentType.Pkcs12, password));
        }
        else
        {
            using X509Certificate2 leaf = X509CertificateLoader.LoadCertificate(ServerCertificate.RawData);
            File.WriteAllBytes(file, leaf.Export(X509ContentType.Pkcs12, password));
        }

        return file;
    }

    public void Dispose()
    {
        ServerCertificate.Dispose();
        _directory.Delete(recursive: true);
    }

    private static X509Certificate2 CreateAuthority(DateTimeOffset now)
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=Vertigo Test Root", key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        return request.CreateSelfSigned(now.AddDays(-30), now.AddDays(60));
    }

    private static X509Certificate2 CreateServerCertificate(
        X509Certificate2 authority, DateTimeOffset now, string certificateCase)
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new($"CN={ServiceEndpoints.ServerIdentity}", key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        string purpose = ServerCertificateIdentity.AuthenticationOid;
        if (certificateCase == WrongUsage)
        {
            purpose = "1.3.6.1.5.5.7.3.2";
        }

        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new(purpose) }, false));
        if (certificateCase != CommonNameOnly)
        {
            SubjectAlternativeNameBuilder names = new();
            names.AddDnsName(certificateCase == WrongName ? "incorrect-identity" : ServiceEndpoints.ServerIdentity);
            request.CertificateExtensions.Add(names.Build());
        }

        DateTimeOffset notBefore = certificateCase == Future ? now.AddDays(1) : now.AddDays(-10);
        DateTimeOffset notAfter = certificateCase == Expired ? now.AddDays(-1) : now.AddDays(30);
        byte[] serialNumber = RandomNumberGenerator.GetBytes(16);
        using X509Certificate2 leaf = request.Create(authority, notBefore, notAfter, serialNumber);
        using X509Certificate2 leafWithKey = leaf.CopyWithPrivateKey(key);
        return X509CertificateLoader.LoadPkcs12(leafWithKey.Export(X509ContentType.Pkcs12),
            password: null, X509KeyStorageFlags.Exportable);
    }
}
