using System.IdentityModel.Selectors;
using System.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Client.Networking.Transport;

internal sealed class ServerCertificateValidator : X509CertificateValidator
{
    private const string RootFileName = "vertigo-ca.crt";
    internal static readonly string DefaultRootPath = Path.Combine(AppContext.BaseDirectory, RootFileName);

    private readonly string _rootPath;

    public ServerCertificateValidator(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        _rootPath = Path.GetFullPath(rootPath, AppContext.BaseDirectory);
    }

    internal void ValidateTrustConfiguration()
    {
        using X509Certificate2 root = LoadRoot();
        EnsureRootIsValid(root);
    }

    public override void Validate(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        using X509Certificate2 root = LoadRoot();
        EnsureRootIsValid(root);
        try
        {
            using X509Chain chain = new();
            ConfigureChain(chain.ChainPolicy, root);
            EnsureServerIdentity(certificate);
            if (!ServerCertificateIdentity.IsServerCertificate(certificate) || !chain.Build(certificate))
            {
                throw new SecurityTokenValidationException(
                    "The NetTCP server certificate trust is invalid.");
            }
        }
        catch (CryptographicException)
        {
            throw new SecurityTokenValidationException("The NetTCP server certificate could not be validated.");
        }
    }

    private static void EnsureServerIdentity(X509Certificate2 certificate)
    {
        if (!certificate.MatchesHostname(ServiceEndpoints.ServerIdentity,
                allowWildcards: false, allowCommonName: false))
        {
            throw new SecurityTokenValidationException(
                "The NetTCP server certificate identity is invalid.", new ServerIdentityException());
        }
    }

    private X509Certificate2 LoadRoot()
    {
        X509Certificate2 root;
        try
        {
            root = X509CertificateLoader.LoadCertificateFromFile(_rootPath);
        }
        catch (IOException)
        {
            throw new SecurityTokenValidationException($"The trust certificate {RootFileName} could not be read.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new SecurityTokenValidationException($"Access to the trust certificate {RootFileName} was denied.");
        }
        catch (CryptographicException)
        {
            throw new SecurityTokenValidationException($"The trust certificate {RootFileName} is invalid.");
        }

        return root;
    }

    private static void EnsureRootIsValid(X509Certificate2 root)
    {
        DateTime now = DateTime.UtcNow;
        if (!ServerCertificateIdentity.IsRootAuthority(root) || root.NotBefore.ToUniversalTime() > now
            || root.NotAfter.ToUniversalTime() < now)
        {
            throw new SecurityTokenValidationException($"The trust certificate {RootFileName} is not a valid root CA.");
        }
    }

    private static void ConfigureChain(X509ChainPolicy policy, X509Certificate2 root)
    {
        policy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        policy.CustomTrustStore.Add(root);
        policy.ApplicationPolicy.Add(new Oid(ServerCertificateIdentity.AuthenticationOid));
        policy.DisableCertificateDownloads = true;
        // The private offline CA has no revocation service; remove compromised trust material manually.
        policy.RevocationMode = X509RevocationMode.NoCheck;
        policy.VerificationFlags = X509VerificationFlags.NoFlag;
    }
}
