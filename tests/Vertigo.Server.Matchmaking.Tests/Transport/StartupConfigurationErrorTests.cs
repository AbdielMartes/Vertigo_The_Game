using Vertigo.Server.CrossCutting.Configuration;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class StartupConfigurationErrorTests
{
    [Fact]
    public void Describe_ProviderException_UsesControlledFallback()
    {
        InvalidOperationException providerFailure = new("Runtime value from a provider.");

        Assert.Equal("Network configuration failed.",
            StartupConfigurationError.Describe(providerFailure, "Network configuration failed."));
    }

    [Fact]
    public void Describe_ValidatedException_PreservesPublicMessage()
    {
        InvalidOperationException validatedFailure = StartupConfigurationError.Create("Network:Port is invalid.");

        Assert.Equal("Network:Port is invalid.",
            StartupConfigurationError.Describe(validatedFailure, "Network configuration failed."));
    }
}
