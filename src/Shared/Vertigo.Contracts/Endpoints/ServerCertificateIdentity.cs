using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Vertigo.Contracts.Endpoints;

public static class ServerCertificateIdentity
{
    public const string AuthenticationOid = "1.3.6.1.5.5.7.3.1";
    private const string BasicConstraintsOid = "2.5.29.19";
    private const string ExtendedKeyUsageOid = "2.5.29.37";

    public static bool IsServerCertificate(X509Certificate2 certificate)
    {
        X509Extension? constraints = certificate.Extensions[BasicConstraintsOid];
        X509Extension? extendedUsage = certificate.Extensions[ExtendedKeyUsageOid];
        return constraints is X509BasicConstraintsExtension { CertificateAuthority: false }
            && extendedUsage is X509EnhancedKeyUsageExtension usage
            && usage.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == AuthenticationOid)
            && certificate.MatchesHostname(ServiceEndpoints.ServerIdentity, allowWildcards: false,
                allowCommonName: false);
    }

    public static bool IsRootAuthority(X509Certificate2 certificate)
    {
        X509Extension? constraints = certificate.Extensions[BasicConstraintsOid];
        return constraints is X509BasicConstraintsExtension { CertificateAuthority: true }
            && certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData);
    }
}
