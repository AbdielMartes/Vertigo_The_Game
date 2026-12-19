using System.IdentityModel.Selectors;
using System.IdentityModel.Tokens;
using System.ServiceModel.Description;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class ServerCertificateValidatorTests
{
    [Fact]
    public void Validate_WithValidLeaf_AcceptsPrivateAuthority()
    {
        using TestCertificates material = new();
        X509CertificateValidator validator = CreateValidator(material.RootPath);

        Assert.Null(Record.Exception(() => validator.Validate(material.ServerCertificate)));
    }

    [Theory]
    [InlineData(TestCertificates.WrongName)]
    [InlineData(TestCertificates.CommonNameOnly)]
    [InlineData(TestCertificates.Expired)]
    [InlineData(TestCertificates.Future)]
    [InlineData(TestCertificates.WrongUsage)]
    public void Validate_WithInvalidLeaf_RejectsPrivateAuthorityCertificate(string certificateCase)
    {
        using TestCertificates material = new(certificateCase);
        X509CertificateValidator validator = CreateValidator(material.RootPath);

        Assert.Throws<SecurityTokenValidationException>(() => validator.Validate(material.ServerCertificate));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateTrustConfiguration_WithUnavailableRoot_ThrowsInvalidOperationException(bool invalidFile)
    {
        using TestCertificates material = new();
        if (invalidFile)
        {
            File.WriteAllText(material.RootPath, "invalid certificate");
        }
        else
        {
            File.Delete(material.RootPath);
        }

        ClientNetTcpTransport transport = new("127.0.0.1", 8081, material.RootPath);
        InvalidOperationException failure = Assert.ThrowsAny<InvalidOperationException>(
            transport.ValidateTrustConfiguration);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateTrustConfiguration_WithUnavailableRoot_FailureReportsOutcome(bool invalidFile)
    {
        using TestCertificates material = new();
        if (invalidFile)
        {
            File.WriteAllText(material.RootPath, "invalid certificate");
        }
        else
        {
            File.Delete(material.RootPath);
        }

        ClientNetTcpTransport transport = new("127.0.0.1", 8081, material.RootPath);
        InvalidOperationException failure =
            (InvalidOperationException)(Record.Exception(transport.ValidateTrustConfiguration))!;

        Assert.Equal("The server trust configuration is invalid.", failure.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateTrustConfiguration_WithUnavailableRoot_ExcludesRootPath(bool invalidFile)
    {
        using TestCertificates material = new();
        if (invalidFile)
        {
            File.WriteAllText(material.RootPath, "invalid certificate");
        }
        else
        {
            File.Delete(material.RootPath);
        }

        ClientNetTcpTransport transport = new("127.0.0.1", 8081, material.RootPath);
        InvalidOperationException failure =
            (InvalidOperationException)(Record.Exception(transport.ValidateTrustConfiguration))!;

        Assert.DoesNotContain(material.RootPath, failure.ToString(), StringComparison.Ordinal);
    }

    private static X509CertificateValidator CreateValidator(string rootPath)
    {
        ClientCredentials credentials = new();
        ClientNetTcpTransport transport = new("127.0.0.1", 8081, rootPath);
        transport.ConfigureCredentials(credentials);
        return credentials.ServiceCertificate.SslCertificateAuthentication.CustomCertificateValidator;
    }
}
