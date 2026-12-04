using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Validation;

public sealed class LobbyCodeRulesTests
{
    [Theory]
    [InlineData("ABC234")]
    [InlineData(" abc234 ")]
    [InlineData("Z9K8T7")]
    public void TryNormalize_ValidCode_ConfirmsResult(string input)
    {
        bool result = LobbyCodeRules.TryNormalize(input, out string code);

        Assert.True(result);
    }

    [Theory]
    [InlineData("ABC234", "ABC234")]
    [InlineData(" abc234 ", "ABC234")]
    [InlineData("Z9K8T7", "Z9K8T7")]
    public void TryNormalize_ValidCode_MatchesCode(string input, string expected)
    {
        bool result = LobbyCodeRules.TryNormalize(input, out string code);

        Assert.Equal(expected, code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("ＡBC234")]
    [InlineData("ÁBC234")]
    [InlineData("ABC23😀")]
    [InlineData("")]
    [InlineData("ABC23")]
    [InlineData("ABC2345")]
    [InlineData("ABC_34")]
    [InlineData("ABO234")]
    [InlineData("ABI234")]
    [InlineData("AB1234;")]
    public void TryNormalize_InvalidCode_RejectsResult(string? input)
    {
        bool result = LobbyCodeRules.TryNormalize(input, out string code);

        Assert.False(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("ＡBC234")]
    [InlineData("ÁBC234")]
    [InlineData("ABC23😀")]
    [InlineData("")]
    [InlineData("ABC23")]
    [InlineData("ABC2345")]
    [InlineData("ABC_34")]
    [InlineData("ABO234")]
    [InlineData("ABI234")]
    [InlineData("AB1234;")]
    public void TryNormalize_InvalidCode_LeavesCodeEmpty(string? input)
    {
        bool result = LobbyCodeRules.TryNormalize(input, out string code);

        Assert.Empty(code);
    }
}
