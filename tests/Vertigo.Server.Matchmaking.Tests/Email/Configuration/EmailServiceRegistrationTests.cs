using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Email.Transport;

namespace Vertigo.Server.Matchmaking.Tests.Email.Configuration;

public sealed class EmailServiceRegistrationTests
{
    [Fact]
    public void AddEmailServices_WithoutSmtpSection_LeavesGetServiceUnset()
    {
        HostApplicationBuilder builder = CreateBuilder(Environments.Production, hasSmtp: false);

        builder.Services.AddEmailServices(builder.Configuration, builder.Environment);
        using ServiceProvider provider = builder.Services.BuildServiceProvider();

        Assert.Null(provider.GetService<IEmailSender>());
    }

    [Fact]
    public void AddEmailServices_WithoutSmtpSection_SetsGetService()
    {
        HostApplicationBuilder builder = CreateBuilder(Environments.Production, hasSmtp: false);

        builder.Services.AddEmailServices(builder.Configuration, builder.Environment);
        using ServiceProvider provider = builder.Services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<EmailTemplates>());
    }

    [Theory]
    [InlineData(nameof(Environments.Production), "StartTls", "smtp.example.test")]
    [InlineData(nameof(Environments.Staging), "TlsOnConnect", "smtp.example.test")]
    [InlineData(nameof(Environments.Development), "DevelopmentLoopback", "127.0.0.1")]
    public void AddEmailServices_ValidConfiguration_RegistersSmtpSender(
        string environment, string security, string host)
    {
        HostApplicationBuilder builder = CreateBuilder(environment);
        builder.Configuration["Email:Smtp:Security"] = security;
        builder.Configuration["Email:Smtp:Host"] = host;
        if (security != nameof(SmtpTransportSecurity.DevelopmentLoopback))
        {
            builder.Configuration["Email:Smtp:Username"] = "test-user";
            builder.Configuration["Email:Smtp:Password"] = "test-password";
        }

        builder.Services.AddEmailServices(builder.Configuration, builder.Environment);
        using ServiceProvider provider = builder.Services.BuildServiceProvider();

        Assert.IsType<SmtpEmailSender>(provider.GetRequiredService<IEmailSender>());
    }

    [Theory]
    [InlineData(nameof(Environments.Production))]
    [InlineData(nameof(Environments.Staging))]
    public void AddEmailServices_LoopbackOutsideDevelopment_ThrowsInvalidOperationException(string environment)
    {
        HostApplicationBuilder builder = CreateBuilder(environment);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => builder.Services.AddEmailServices(builder.Configuration, builder.Environment));
    }

    [Theory]
    [InlineData(nameof(Environments.Production))]
    [InlineData(nameof(Environments.Staging))]
    public void AddEmailServices_LoopbackOutsideDevelopment_ErrorReportsOutcome(string environment)
    {
        HostApplicationBuilder builder = CreateBuilder(environment);

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(() =>
            builder.Services.AddEmailServices(builder.Configuration, builder.Environment)))!;

        Assert.Contains("Email:Smtp:Security", error.Message);
    }

    [Theory]
    [InlineData("Host", "smtp.example.test")]
    [InlineData("Host", "localhost")]
    [InlineData("Password", "test-password")]
    [InlineData("Security", "None")]
    [InlineData("Security", "StartTls")]
    [InlineData("Port", "0")]
    [InlineData("Port", "65536")]
    [InlineData("SenderAddress", "Name <sender@example.test>")]
    [InlineData("SenderName", "Display\nName")]
    [InlineData("TimeoutSeconds", "121")]
    public void AddEmailServices_InvalidConfiguration_ThrowsInvalidOperationException(
        string key, string value)
    {
        HostApplicationBuilder builder = CreateBuilder(Environments.Development);
        builder.Configuration[$"Email:Smtp:{key}"] = value;

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => builder.Services.AddEmailServices(builder.Configuration, builder.Environment));
    }

    [Theory]
    [InlineData("Host", "smtp.example.test", "Security")]
    [InlineData("Host", "localhost", "Security")]
    [InlineData("Password", "test-password", "Security")]
    [InlineData("Security", "None", "Security")]
    [InlineData("Security", "StartTls", "Username")]
    [InlineData("Port", "0", "Port")]
    [InlineData("Port", "65536", "Port")]
    [InlineData("SenderAddress", "Name <sender@example.test>", "SenderAddress")]
    [InlineData("SenderName", "Display\nName", "SenderName")]
    [InlineData("TimeoutSeconds", "121", "TimeoutSeconds")]
    public void AddEmailServices_InvalidConfiguration_IncludesInvalidSetting(
        string key, string value, string invalidSetting)
    {
        HostApplicationBuilder builder = CreateBuilder(Environments.Development);
        builder.Configuration[$"Email:Smtp:{key}"] = value;

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(() =>
            builder.Services.AddEmailServices(builder.Configuration, builder.Environment)))!;

        Assert.Contains($"Email:Smtp:{invalidSetting}", error.Message);
    }

    [Theory]
    [InlineData("Host", "smtp.example.test")]
    [InlineData("Host", "localhost")]
    [InlineData("Password", "test-password")]
    [InlineData("Security", "None")]
    [InlineData("Security", "StartTls")]
    [InlineData("Port", "0")]
    [InlineData("Port", "65536")]
    [InlineData("SenderAddress", "Name <sender@example.test>")]
    [InlineData("SenderName", "Display\nName")]
    [InlineData("TimeoutSeconds", "121")]
    public void AddEmailServices_InvalidConfiguration_LeavesUnsetInnerException(
        string key, string value)
    {
        HostApplicationBuilder builder = CreateBuilder(Environments.Development);
        builder.Configuration[$"Email:Smtp:{key}"] = value;

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(() =>
            builder.Services.AddEmailServices(builder.Configuration, builder.Environment)))!;

        Assert.Null(error.InnerException);
    }

    [Fact]
    public void AddEmailServices_MalformedBindingValue_ThrowsInvalidOperationException()
    {
        const string SensitiveValue = "test-secret-in-wrong-setting";
        HostApplicationBuilder builder = CreateBuilder(Environments.Development);
        builder.Configuration["Email:Smtp:TimeoutSeconds"] = SensitiveValue;

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => builder.Services.AddEmailServices(builder.Configuration, builder.Environment));
    }

    [Fact]
    public void AddEmailServices_MalformedBindingValue_ErrorReportsOutcome()
    {
        const string SensitiveValue = "test-secret-in-wrong-setting";
        HostApplicationBuilder builder = CreateBuilder(Environments.Development);
        builder.Configuration["Email:Smtp:TimeoutSeconds"] = SensitiveValue;

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(() =>
            builder.Services.AddEmailServices(builder.Configuration, builder.Environment)))!;

        Assert.Contains("Email:Smtp", error.Message);
    }

    [Fact]
    public void AddEmailServices_MalformedBindingValue_ExcludesSensitiveValue()
    {
        const string SensitiveValue = "test-secret-in-wrong-setting";
        HostApplicationBuilder builder = CreateBuilder(Environments.Development);
        builder.Configuration["Email:Smtp:TimeoutSeconds"] = SensitiveValue;

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(() =>
            builder.Services.AddEmailServices(builder.Configuration, builder.Environment)))!;

        Assert.DoesNotContain(SensitiveValue, error.ToString());
    }

    [Fact]
    public void AddEmailServices_MalformedBindingValue_LeavesUnsetInnerException()
    {
        const string SensitiveValue = "test-secret-in-wrong-setting";
        HostApplicationBuilder builder = CreateBuilder(Environments.Development);
        builder.Configuration["Email:Smtp:TimeoutSeconds"] = SensitiveValue;

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(() =>
            builder.Services.AddEmailServices(builder.Configuration, builder.Environment)))!;

        Assert.Null(error.InnerException);
    }

    private static HostApplicationBuilder CreateBuilder(string environment, bool hasSmtp = true)
    {
        HostApplicationBuilder builder = new(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        if (hasSmtp)
        {
            builder.Configuration["Email:Smtp:Host"] = "127.0.0.1";
            builder.Configuration["Email:Smtp:Security"] = "DevelopmentLoopback";
            builder.Configuration["Email:Smtp:Port"] = "1025";
            builder.Configuration["Email:Smtp:SenderAddress"] = "sender@example.test";
            builder.Configuration["Email:Smtp:SenderName"] = "Vértigo";
        }

        return builder;
    }
}
