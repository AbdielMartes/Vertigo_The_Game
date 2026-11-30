using Vertigo.Server.CrossCutting.Security;
using Vertigo.Server.CrossCutting.Security.Implementations;

namespace Vertigo.Server.Matchmaking.Tests.Authentication;

public sealed class SessionTokenRulesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public void HasValidFormat_InvalidLength_ReturnsFalse(string? token)
    {
        bool isValid = SessionTokenRules.HasValidFormat(token);

        Assert.False(isValid);
    }

    [Fact]
    public void HasValidFormat_NonHexadecimalToken_ReturnsFalse()
    {
        string token = new('z', SessionTokenRules.EncodedLength);

        bool isValid = SessionTokenRules.HasValidFormat(token);

        Assert.False(isValid);
    }

    [Fact]
    public void HasValidFormat_GeneratedToken_ReturnsTrue()
    {
        TokenGenerator generator = new();
        string token = generator.GenerateSessionToken();

        bool isValid = SessionTokenRules.HasValidFormat(token);

        Assert.True(isValid);
    }
}
