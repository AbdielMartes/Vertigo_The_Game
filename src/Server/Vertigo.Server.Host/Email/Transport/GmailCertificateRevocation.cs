using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PlatformCertificate = System.Security.Cryptography.X509Certificates.X509Certificate;
using Microsoft.Extensions.Caching.Memory;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Pkix;
using Org.BouncyCastle.Security.Certificates;
using Org.BouncyCastle.Utilities.Collections;
using Org.BouncyCastle.X509;
using PkixCertificate = Org.BouncyCastle.X509.X509Certificate;
using Vertigo.Server.Host.Email.Configuration;

namespace Vertigo.Server.Host.Email.Transport;

internal static class GmailCertificateRevocation
{
    private const string SmtpHost = "smtp.gmail.com";
    private const int MaximumChainLength = 6;
    private const int MaximumLists = 8;
    private const string IssuingDistributionPointOid = "2.5.29.28";
    private static readonly TimeSpan DownloadBudget = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(15);
    private static readonly MemoryCache VerifiedChains = new(new MemoryCacheOptions { SizeLimit = 16 });

    internal static bool IsApplicable(SmtpSettings settings, bool isMacOS)
    {
        return isMacOS && settings.Port == 587 && settings.Security == SmtpTransportSecurity.StartTls
            && string.Equals(settings.Host, SmtpHost, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool Validate((PlatformCertificate? Certificate, X509Chain? Chain, SslPolicyErrors Errors) peer,
        CancellationToken deadline)
    {
        bool valid = false;
        if (peer.Errors == SslPolicyErrors.None)
        {
            valid = !deadline.IsCancellationRequested;
        }
        else if (peer.Chain is { } chain && IsSupplementRequired(peer.Errors, chain.ChainStatus)
            && peer.Certificate is X509Certificate2 leaf && IsMatchingPeer(leaf, chain))
        {
            using CancellationTokenSource bounded = CancellationTokenSource.CreateLinkedTokenSource(deadline);
            bounded.CancelAfter(DownloadBudget);
            valid = CheckPath(chain, bounded.Token);
        }

        return valid;
    }

    internal static bool IsSupplementRequired(SslPolicyErrors errors, X509ChainStatus[]? status)
    {
        const X509ChainStatusFlags Unknown = X509ChainStatusFlags.RevocationStatusUnknown;
        const X509ChainStatusFlags Allowed = Unknown | X509ChainStatusFlags.OfflineRevocation;
        return errors == SslPolicyErrors.RemoteCertificateChainErrors && status is not null
            && status.Any(entry => (entry.Status & Unknown) != 0)
            && status.All(entry => (entry.Status & ~Allowed) == 0);
    }

    internal static bool IsMatchingPeer(X509Certificate2 leaf, X509Chain? chain)
    {
        return chain is not null && chain.ChainElements.Count is >= 2 and <= MaximumChainLength
            && leaf.RawDataMemory.Span.SequenceEqual(chain.ChainElements[0].Certificate.RawDataMemory.Span)
            && leaf.MatchesHostname(SmtpHost, allowWildcards: true, allowCommonName: false);
    }

    internal static bool VerifyPath(PkixCertificate[] certificates, X509Crl[] lists, DateTime now)
    {
        if (certificates.Length is < 2 or > MaximumChainLength || lists.Length is 0 or > MaximumLists
            || !lists.All(list => IsCurrentCompleteList(list, now)))
        {
            return false;
        }

        bool verified = false;
        try
        {
            PkixParameters policy = new(new HashSet<TrustAnchor> { new(certificates[^1], null) })
            {
                Date = now,
                IsRevocationEnabled = true
            };
            policy.AddStoreCrl(CollectionUtilities.CreateStore(lists));
            PkixCertPath path = new(certificates[..^1]);
            new PkixCertPathValidator().Validate(path, policy);
            verified = true;
        }
        catch (Exception ex) when (ex is PkixCertPathValidatorException or CertificateException or CrlException
                                   or ArgumentException)
        {
            verified = false;
        }

        return verified;
    }

    internal static Uri[] DistributionPoints(PkixCertificate certificate)
    {
        Asn1OctetString extension = certificate.GetExtensionValue(X509Extensions.CrlDistributionPoints);
        if (extension is null)
        {
            return [];
        }

        CrlDistPoint points = CrlDistPoint.GetInstance(Asn1Object.FromByteArray(extension.GetOctets()));
        return points.GetDistributionPoints()
            .Where(point => point.DistributionPointName?.Type == DistributionPointName.FullName)
            .SelectMany(point => GeneralNames.GetInstance(point.DistributionPointName.Name).GetNames())
            .Where(name => name.TagNo == GeneralName.UniformResourceIdentifier)
            .Select(name => DerIA5String.GetInstance(name.Name).GetString())
            .Select(value => Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ? uri : null)
            .OfType<Uri>().Where(GoogleCrlDownload.IsAllowed).Distinct().ToArray();
    }

    private static bool CheckPath(X509Chain chain, CancellationToken cancellationToken)
    {
        bool verified = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string key = string.Join("/", chain.ChainElements.Select(
                element => element.Certificate.GetCertHashString(HashAlgorithmName.SHA256)));
            verified = VerifiedChains.TryGetValue(key, out _)
                ? !cancellationToken.IsCancellationRequested
                : CheckAndCachePath(chain, key, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException or OperationCanceledException
                                   or ArgumentException or CertificateException or CrlException)
        {
            verified = false;
        }

        return verified;
    }

    private static bool CheckAndCachePath(X509Chain chain, string key, CancellationToken cancellationToken)
    {
        X509CertificateParser parser = new();
        PkixCertificate[] certificates = chain.ChainElements
            .Select(element => parser.ReadCertificate(element.Certificate.RawData)).ToArray();
        X509Crl[] lists = ReadLists(certificates[..^1], cancellationToken);
        DateTime now = DateTime.UtcNow;
        bool verified = VerifyPath(certificates, lists, now) && !cancellationToken.IsCancellationRequested;
        if (verified)
        {
            CacheSuccess((key, now), certificates, lists);
        }

        return verified;
    }

    private static bool IsCurrentCompleteList(X509Crl list, DateTime now)
    {
        return list.ThisUpdate <= now && list.NextUpdate > now
            && list.GetExtensionValue(X509Extensions.DeltaCrlIndicator) is null
            && (list.GetCriticalExtensionOids()?.All(oid => oid == IssuingDistributionPointOid) ?? true);
    }

    private static X509Crl[] ReadLists(PkixCertificate[] certificates, CancellationToken cancellationToken)
    {
        HashSet<Uri> locations = new();
        foreach (PkixCertificate certificate in certificates)
        {
            Uri[] points = DistributionPoints(certificate);
            if (points.Length == 0)
            {
                throw new IOException("A Google CRL distribution point is unavailable.");
            }

            locations.UnionWith(points);
            if (locations.Count > MaximumLists)
            {
                throw new IOException("Too many Google CRL distribution points.");
            }
        }

        X509CrlParser parser = new();
        return locations.Select(uri => parser.ReadCrl(GoogleCrlDownload.Read(uri, cancellationToken))).ToArray();
    }

    private static void CacheSuccess((string Key, DateTime Now) verification, PkixCertificate[] certificates,
        X509Crl[] lists)
    {
        DateTime expiry = lists.Select(list => list.NextUpdate.GetValueOrDefault())
            .Concat(certificates.Select(certificate => certificate.NotAfter))
            .Append(verification.Now + CacheLifetime).Min();
        VerifiedChains.Set(verification.Key, true, new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpiration = new DateTimeOffset(expiry, TimeSpan.Zero)
        });
    }
}
