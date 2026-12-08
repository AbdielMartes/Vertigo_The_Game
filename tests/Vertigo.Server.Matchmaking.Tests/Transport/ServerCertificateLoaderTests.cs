using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Vertigo.Server.Host.Transport;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class ServerCertificateLoaderTests
{
    private const string CertificatePathKey = "Network:Certificate:Path";
    private const string CertificatePasswordKey = "Network:Certificate:Password";
    private const string TestPassword = "test-password";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Load_WithPortablePath_ConfirmsHasPrivateKey(bool useRelativePath)
    {
        using TestCertificates material = new();
        string original = material.SavePfx(TestPassword);
        string pfx = Path.Combine(TestValue.Require(Path.GetDirectoryName(original)), "certificado Vértigo.pfx");
        File.Move(original, pfx);
        string configuredPath = useRelativePath ? Path.GetRelativePath(AppContext.BaseDirectory, pfx) : pfx;
        IConfiguration configuration = Configure(configuredPath, TestPassword);

        using X509Certificate2 loaded = ServerCertificateLoader.Load(configuration);

        Assert.True(loaded.HasPrivateKey);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Load_WithPortablePath_MatchesThumbprintThumbprint(bool useRelativePath)
    {
        using TestCertificates material = new();
        string original = material.SavePfx(TestPassword);
        string pfx = Path.Combine(TestValue.Require(Path.GetDirectoryName(original)), "certificado Vértigo.pfx");
        File.Move(original, pfx);
        string configuredPath = useRelativePath ? Path.GetRelativePath(AppContext.BaseDirectory, pfx) : pfx;
        IConfiguration configuration = Configure(configuredPath, TestPassword);

        using X509Certificate2 loaded = ServerCertificateLoader.Load(configuration);

        Assert.Equal(material.ServerCertificate.Thumbprint, loaded.Thumbprint);
    }

    [Theory]
    [InlineData(TestCertificates.WrongName)]
    [InlineData(TestCertificates.Expired)]
    [InlineData(TestCertificates.Future)]
    [InlineData(TestCertificates.WrongUsage)]
    public void Load_WithInvalidLeaf_ThrowsInvalidOperationException(string certificateCase)
    {
        using TestCertificates material = new(certificateCase);
        IConfiguration configuration = Configure(material.SavePfx(TestPassword), TestPassword);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ServerCertificateLoader.Load(configuration));
    }

    [Theory]
    [InlineData(TestCertificates.WrongName)]
    [InlineData(TestCertificates.Expired)]
    [InlineData(TestCertificates.Future)]
    [InlineData(TestCertificates.WrongUsage)]
    public void Load_WithInvalidLeaf_FailureReportsOutcome(string certificateCase)
    {
        using TestCertificates material = new(certificateCase);
        IConfiguration configuration = Configure(material.SavePfx(TestPassword), TestPassword);

        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.Contains("invalid identity, purpose or validity period", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_WithoutPrivateKey_ThrowsInvalidOperationException()
    {
        using TestCertificates material = new();
        string pfx = material.SavePfx(TestPassword, includePrivateKey: false);
        IConfiguration configuration = Configure(pfx, TestPassword);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ServerCertificateLoader.Load(configuration));
    }

    [Fact]
    public void Load_WithoutPrivateKey_FailureReportsOutcome()
    {
        using TestCertificates material = new();
        string pfx = material.SavePfx(TestPassword, includePrivateKey: false);
        IConfiguration configuration = Configure(pfx, TestPassword);

        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.Contains("private key", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, TestPassword)]
    [InlineData("unused.pfx", "")]
    public void Load_WithMissingConfiguration_ThrowsInvalidOperationException(string? path, string? password)
    {
        IConfiguration configuration = Configure(path, password);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ServerCertificateLoader.Load(configuration));
    }

    [Theory]
    [InlineData(null, TestPassword, CertificatePathKey)]
    [InlineData("unused.pfx", "", CertificatePasswordKey)]
    public void Load_WithMissingConfiguration_IncludesExpectedKey(string? path, string? password, string expectedKey)
    {
        IConfiguration configuration = Configure(path, password);

        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.Contains(expectedKey, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_WithMissingFile_ThrowsInvalidOperationException()
    {
        using TestCertificates material = new();
        string missing = Path.ChangeExtension(material.RootPath, ".pfx");
        IConfiguration configuration = Configure(missing, TestPassword);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ServerCertificateLoader.Load(configuration));
    }

    [Fact]
    public void Load_WithMissingFile_IncludesCertificatePathKey()
    {
        using TestCertificates material = new();
        string missing = Path.ChangeExtension(material.RootPath, ".pfx");
        IConfiguration configuration = Configure(missing, TestPassword);

        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.Contains(CertificatePathKey, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_WithMissingFile_ExcludesMissing()
    {
        using TestCertificates material = new();
        string missing = Path.ChangeExtension(material.RootPath, ".pfx");
        IConfiguration configuration = Configure(missing, TestPassword);

        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.DoesNotContain(missing, failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_WithUnreadablePfx_ThrowsInvalidOperationException(bool corruptFile)
    {
        using TestCertificates material = new();
        string pfx = material.SavePfx(TestPassword);
        const string WrongPassword = "wrong-test-password";
        if (corruptFile)
        {
            File.WriteAllText(pfx, "test corrupt PFX");
        }

        IConfiguration configuration = Configure(pfx, WrongPassword);
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ServerCertificateLoader.Load(configuration));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_WithUnreadablePfx_IncludesCertificatePasswordKey(bool corruptFile)
    {
        using TestCertificates material = new();
        string pfx = material.SavePfx(TestPassword);
        const string WrongPassword = "wrong-test-password";
        if (corruptFile)
        {
            File.WriteAllText(pfx, "test corrupt PFX");
        }

        IConfiguration configuration = Configure(pfx, WrongPassword);
        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.Contains(CertificatePasswordKey, failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_WithUnreadablePfx_ExcludesWrongPassword(bool corruptFile)
    {
        using TestCertificates material = new();
        string pfx = material.SavePfx(TestPassword);
        const string WrongPassword = "wrong-test-password";
        if (corruptFile)
        {
            File.WriteAllText(pfx, "test corrupt PFX");
        }

        IConfiguration configuration = Configure(pfx, WrongPassword);
        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.DoesNotContain(WrongPassword, failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_WithUnreadablePfx_ExcludesPfx(bool corruptFile)
    {
        using TestCertificates material = new();
        string pfx = material.SavePfx(TestPassword);
        const string WrongPassword = "wrong-test-password";
        if (corruptFile)
        {
            File.WriteAllText(pfx, "test corrupt PFX");
        }

        IConfiguration configuration = Configure(pfx, WrongPassword);
        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            ServerCertificateLoader.Load(configuration)))!;

        Assert.DoesNotContain(pfx, failure.Message, StringComparison.Ordinal);
    }

    private static IConfiguration Configure(string? path, string? password)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [CertificatePathKey] = path,
            [CertificatePasswordKey] = password
        }).Build();
    }
}
