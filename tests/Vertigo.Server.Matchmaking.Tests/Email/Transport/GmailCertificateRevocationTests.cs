using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using PkixCertificate = Org.BouncyCastle.X509.X509Certificate;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Email.Transport;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Email.Transport;

public sealed class GmailCertificateRevocationTests
{
    private const string LeafCrl = "http://c.pki.goog/sample/partition.crl";
    private const string IntermediateCrl = "http://c.pki.goog/sample/intermediate.crl";
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Theory]
    [InlineData("gmail-macos", true)]
    [InlineData("other-platform", false)]
    [InlineData("other-provider", false)]
    [InlineData("implicit-tls", false)]
    public void AppliesTo_PlatformHostPortAndSecurity_OnlyEnablesMacGmailStartTls(string scenario, bool expected)
    {
        SmtpSettings settings = new()
        {
            Host = scenario == "other-provider" ? "smtp-relay.brevo.com" : "smtp.gmail.com",
            Port = scenario == "implicit-tls" ? 465 : 587,
            Security = scenario == "implicit-tls" ? SmtpTransportSecurity.TlsOnConnect : SmtpTransportSecurity.StartTls
        };

        Assert.Equal(expected, GmailCertificateRevocation.IsApplicable(settings, scenario != "other-platform"));
    }

    [Theory]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors, X509ChainStatusFlags.RevocationStatusUnknown, true)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors,
        X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation, true)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors, X509ChainStatusFlags.OfflineRevocation, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors,
        X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.Revoked, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors,
        X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.NotTimeValid, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors,
        X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.UntrustedRoot, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors,
        X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.NotValidForUsage, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch,
        X509ChainStatusFlags.RevocationStatusUnknown, false)]
    public void NeedsSupplement_CertificateValidationErrors_OnlyAllowsIndeterminateRevocation(SslPolicyErrors errors,
        X509ChainStatusFlags status, bool expected)
    {
        Assert.Equal(expected, GmailCertificateRevocation.IsSupplementRequired(errors,
            [new X509ChainStatus { Status = status }]));
    }

    [Fact]
    public void MatchesPeer_NameAndChainLeaf_ConfirmsIsMatchingPeer()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        using X509Certificate2 wrongName = fixture.IssueLeaf("other.example.test");
        using X509Chain actual = fixture.BuildChain(fixture.Leaf);
        using X509Chain wrong = fixture.BuildChain(wrongName);
        using X509Chain renewedChain = fixture.BuildChain(renewed);

        Assert.True(GmailCertificateRevocation.IsMatchingPeer(fixture.Leaf, actual));
    }

    [Fact]
    public void MatchesPeer_NameAndChainLeaf_RejectsIsMatchingPeer()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        using X509Certificate2 wrongName = fixture.IssueLeaf("other.example.test");
        using X509Chain actual = fixture.BuildChain(fixture.Leaf);
        using X509Chain wrong = fixture.BuildChain(wrongName);
        using X509Chain renewedChain = fixture.BuildChain(renewed);

        _ = GmailCertificateRevocation.IsMatchingPeer(fixture.Leaf, actual);

        Assert.False(GmailCertificateRevocation.IsMatchingPeer(renewed, actual));
    }

    [Fact]
    public void MatchesPeer_NameAndChainLeaf_RejectsGmailCertificateRevocationIsMatchingPeer()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        using X509Certificate2 wrongName = fixture.IssueLeaf("other.example.test");
        using X509Chain actual = fixture.BuildChain(fixture.Leaf);
        using X509Chain wrong = fixture.BuildChain(wrongName);
        using X509Chain renewedChain = fixture.BuildChain(renewed);

        _ = GmailCertificateRevocation.IsMatchingPeer(fixture.Leaf, actual);
        _ = GmailCertificateRevocation.IsMatchingPeer(renewed, actual);

        Assert.False(GmailCertificateRevocation.IsMatchingPeer(wrongName, wrong));
    }

    [Fact]
    public void MatchesPeer_NameAndChainLeaf_ConfirmsGmailCertificateRevocationIsMatchingPeer()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        using X509Certificate2 wrongName = fixture.IssueLeaf("other.example.test");
        using X509Chain actual = fixture.BuildChain(fixture.Leaf);
        using X509Chain wrong = fixture.BuildChain(wrongName);
        using X509Chain renewedChain = fixture.BuildChain(renewed);

        _ = GmailCertificateRevocation.IsMatchingPeer(fixture.Leaf, actual);
        _ = GmailCertificateRevocation.IsMatchingPeer(renewed, actual);
        _ = GmailCertificateRevocation.IsMatchingPeer(wrongName, wrong);

        Assert.True(GmailCertificateRevocation.IsMatchingPeer(renewed, renewedChain));
    }

    [Fact]
    public void VerifyPath_ScopedEvidenceAndNormalRenewal_ConfirmsVerifyPath()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        X509Crl[] evidence = [fixture.PartitionedList(LeafCrl), MakeList(fixture.Root)];

        Assert.True(GmailCertificateRevocation.VerifyPath(fixture.Path(), evidence, Now.UtcDateTime));
    }

    [Fact]
    public void VerifyPath_ScopedEvidenceAndNormalRenewal_ConfirmsPathVerifyPath()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        X509Crl[] evidence = [fixture.PartitionedList(LeafCrl), MakeList(fixture.Root)];

        _ = GmailCertificateRevocation.VerifyPath(fixture.Path(), evidence, Now.UtcDateTime);

        Assert.True(GmailCertificateRevocation.VerifyPath(fixture.Path(renewed), evidence, Now.UtcDateTime));
    }

    [Fact]
    public void VerifyPath_ScopedEvidenceAndNormalRenewal_MatchesSingle()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        X509Crl[] evidence = [fixture.PartitionedList(LeafCrl), MakeList(fixture.Root)];

        _ = GmailCertificateRevocation.VerifyPath(fixture.Path(), evidence, Now.UtcDateTime);
        _ = GmailCertificateRevocation.VerifyPath(fixture.Path(renewed), evidence, Now.UtcDateTime);

        Assert.Equal(new Uri(LeafCrl), GmailCertificateRevocation.DistributionPoints(fixture.Path()[0]).First());
    }

    [Fact]
    public void VerifyPath_ScopedEvidenceAndNormalRenewal_HasOneDistributionPoints()
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 renewed = fixture.IssueLeaf("smtp.gmail.com");
        X509Crl[] evidence = [fixture.PartitionedList(LeafCrl), MakeList(fixture.Root)];

        _ = GmailCertificateRevocation.VerifyPath(fixture.Path(), evidence, Now.UtcDateTime);
        _ = GmailCertificateRevocation.VerifyPath(fixture.Path(renewed), evidence, Now.UtcDateTime);

        Assert.Single(GmailCertificateRevocation.DistributionPoints(fixture.Path()[0]));
    }

    [Theory]
    [InlineData("revoked-leaf")]
    [InlineData("revoked-intermediate")]
    [InlineData("expired-certificate")]
    [InlineData("expired-crl")]
    [InlineData("wrong-crl-issuer")]
    [InlineData("wrong-crl-signature")]
    [InlineData("wrong-partition")]
    [InlineData("not-yet-valid-crl")]
    [InlineData("missing-crl")]
    [InlineData("untrusted-anchor")]
    public void VerifyPath_InvalidOrInsufficientEvidence_ReturnsFalse(string scenario)
    {
        using CertificateFixture fixture = new();
        using X509Certificate2 expired = fixture.IssueLeaf("smtp.gmail.com", expired: true);
        X509Crl[] lists = BuildRevocationEvidence(fixture, scenario);
        PkixCertificate[] path = fixture.Path(scenario == "expired-certificate" ? expired : null,
            scenario == "untrusted-anchor" ? fixture.OtherRoot : null);

        Assert.False(GmailCertificateRevocation.VerifyPath(path, lists, Now.UtcDateTime));
    }

    private static X509Crl[] BuildRevocationEvidence(CertificateFixture fixture, string scenario)
    {
        X509Crl intermediate = scenario == "revoked-intermediate"
            ? MakeList(fixture.Root, fixture.Intermediate) : MakeList(fixture.Root);
        return scenario switch
        {
            "missing-crl" => [intermediate],
            "revoked-leaf" => [MakeList(fixture.Intermediate, fixture.Leaf), intermediate],
            "expired-crl" => [MakeList(fixture.Intermediate, dates: (Now.AddHours(-1), Now.AddMinutes(-1))),
                intermediate],
            "not-yet-valid-crl" => [MakeList(fixture.Intermediate, dates: (Now.AddMinutes(1), Now.AddDays(1))),
                intermediate],
            "wrong-crl-issuer" => [MakeList(fixture.OtherRoot), intermediate],
            "wrong-crl-signature" => [fixture.PartitionedList(LeafCrl, wrongSignature: true), intermediate],
            "wrong-partition" => [fixture.PartitionedList("http://c.pki.goog/sample/other.crl"), intermediate],
            _ => [fixture.PartitionedList(LeafCrl), intermediate]
        };
    }

    [Theory]
    [InlineData("http://c.pki.goog/sample/list.crl", true)]
    [InlineData("http://c.pki.goog.evil.test/sample/list.crl", false)]
    [InlineData("http://c.pki.goog:8080/sample/list.crl", false)]
    [InlineData("http://127.0.0.1/sample/list.crl", false)]
    [InlineData("http://name@c.pki.goog/sample/list.crl", false)]
    [InlineData("http://c.pki.goog/sample/list.crl?external=1", false)]
    public void IsAllowed_CrlLocations_AcceptsOnlyPermittedOrigins(string location, bool expected)
    {
        Assert.Equal(expected, GoogleCrlDownload.IsAllowed(new Uri(location)));
    }

    [Theory]
    [InlineData("192.178.56.35", true)]
    [InlineData("2607:f8b0:4012:820::2003", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.10.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("2002:7f00:1::1", false)]
    public void IsPublicAddress_PrivateAndTransitionDestinations_ReturnsFalse(string address, bool expected)
    {
        Assert.Equal(expected, GoogleCrlDownload.IsPublicAddress(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Redirect)]
    public async Task ReadAsync_UnavailableOrRedirectedList_RejectsEvidence(HttpStatusCode result)
    {
        using HttpClient client = new(new Handler(_ => Task.FromResult(new HttpResponseMessage(result))));
        await Assert.ThrowsAsync<IOException>(() => GoogleCrlDownload.ReadAsync(client, new Uri(LeafCrl),
            CancellationToken.None));
    }

    [Fact]
    public async Task ReadAsync_NetworkFailureAndTimeout_ThrowsHttpRequestException()
    {
        using HttpClient failure = new(new Handler(_ => throw new HttpRequestException()));
        using HttpClient slow = new(new Handler(async token =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        using CancellationTokenSource deadline = new(TimeSpan.FromMilliseconds(80));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => GoogleCrlDownload.ReadAsync(failure, new Uri(LeafCrl), CancellationToken.None));
    }

    [Fact]
    public async Task ReadAsync_NetworkFailureAndTimeout_ThrowsOperationCanceledException()
    {
        using HttpClient failure = new(new Handler(_ => throw new HttpRequestException()));
        using HttpClient slow = new(new Handler(async token =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        using CancellationTokenSource deadline = new(TimeSpan.FromMilliseconds(80));

        await Record.ExceptionAsync(() => GoogleCrlDownload.ReadAsync(failure, new Uri(LeafCrl),
            CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => GoogleCrlDownload.ReadAsync(slow, new Uri(LeafCrl), deadline.Token));
    }

    [Fact]
    public async Task ReadAsync_OversizedEvidence_RejectsDownload()
    {
        using HttpClient client = new(new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(new byte[2 * 1024 * 1024 + 1])
        })));
        await Assert.ThrowsAsync<IOException>(() => GoogleCrlDownload.ReadAsync(client, new Uri(LeafCrl),
            CancellationToken.None));
    }

    private static X509Crl MakeList(X509Certificate2 issuer, X509Certificate2? revoked = null,
        (DateTimeOffset ThisUpdate, DateTimeOffset NextUpdate)? dates = null)
    {
        CertificateRevocationListBuilder builder = new();
        if (revoked is not null)
        {
            builder.AddEntry(revoked, Now.AddHours(-2), X509RevocationReason.KeyCompromise);
        }

        return new X509CrlParser().ReadCrl(builder.Build(issuer, 1, dates?.NextUpdate ?? Now.AddDays(1),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, dates?.ThisUpdate ?? Now.AddHours(-1)));
    }

    private sealed class Handler : HttpMessageHandler
    {
        private readonly Func<CancellationToken, Task<HttpResponseMessage>> _response;

        internal Handler(Func<CancellationToken, Task<HttpResponseMessage>> response)
        {
            _response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return _response(cancellationToken);
        }
    }

    private sealed class CertificateFixture : IDisposable
    {
        internal X509Certificate2 Root { get; } = CreateRoot("Trusted test root");
        internal X509Certificate2 OtherRoot { get; } = CreateRoot("Untrusted test root");
        internal X509Certificate2 Intermediate { get; }
        internal X509Certificate2 Leaf { get; }

        internal CertificateFixture()
        {
            using RSA key = RSA.Create(2048);
            CertificateRequest request = CreateRequest("CN=Test intermediate", key, true);
            request.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension(
                [IntermediateCrl]));
            using X509Certificate2 issued = request.Create(Root, Now.AddDays(-3), Now.AddDays(5), RandomNumberGenerator
                .GetBytes(12));
            Intermediate = issued.CopyWithPrivateKey(key);
            Leaf = IssueLeaf("smtp.gmail.com");
        }

        internal X509Certificate2 IssueLeaf(string host, bool expired = false)
        {
            using RSA key = RSA.Create(2048);
            CertificateRequest request = CreateRequest($"CN={host}", key, false);
            SubjectAlternativeNameBuilder names = new();
            names.AddDnsName(host);
            request.CertificateExtensions.Add(names.Build());
            request.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension(
                [LeafCrl]));
            return request.Create(Intermediate, Now.AddDays(-2), expired ? Now.AddHours(-1) : Now.AddDays(2),
                RandomNumberGenerator.GetBytes(12));
        }

        internal X509Chain BuildChain(X509Certificate2 certificate)
        {
            X509Chain chain = new();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(Root);
            chain.ChainPolicy.ExtraStore.Add(Intermediate);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            Assert.True(chain.Build(certificate));
            return chain;
        }

        internal PkixCertificate[] Path(X509Certificate2? leaf = null, X509Certificate2? root = null)
        {
            X509CertificateParser parser = new();
            return [parser.ReadCertificate((leaf ?? Leaf).RawData), parser.ReadCertificate(Intermediate.RawData),
                parser.ReadCertificate((root ?? Root).RawData)];
        }

        internal X509Crl PartitionedList(string location, bool wrongSignature = false)
        {
            var generator = new X509V2CrlGenerator();
            generator.SetIssuerDN(Path()[1].SubjectDN);
            generator.SetThisUpdate(Now.AddHours(-1).UtcDateTime);
            generator.SetNextUpdate(Now.AddDays(1).UtcDateTime);
            DistributionPointName point = new(new GeneralNames(new GeneralName(GeneralName.UniformResourceIdentifier,
                location)));
            generator.AddExtension(X509Extensions.IssuingDistributionPoint, true,
                new IssuingDistributionPoint(point, true, false, null, false, false));
            using RSA key = TestValue.Require((wrongSignature ? OtherRoot : Intermediate).GetRSAPrivateKey());
            return generator.Generate(new Asn1SignatureFactory("SHA256WITHRSA", DotNetUtilities.GetRsaKeyPair(
                key).Private));
        }

        private static X509Certificate2 CreateRoot(string name)
        {
            using RSA key = RSA.Create(2048);
            return CreateRequest($"CN={name}", key, true).CreateSelfSigned(Now.AddDays(-4), Now.AddDays(8));
        }

        private static CertificateRequest CreateRequest(string subject, RSA key, bool authority)
        {
            CertificateRequest request = new(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(authority, false, 0, true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(authority
                ? X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign : X509KeyUsageFlags.DigitalSignature,
                    true));
            return request;
        }

        public void Dispose()
        {
            Leaf.Dispose();
            Intermediate.Dispose();
            OtherRoot.Dispose();
            Root.Dispose();
        }
    }
}
