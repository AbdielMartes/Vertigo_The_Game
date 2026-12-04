using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.ViewModels.Presentation;

namespace Vertigo.Client.UnitTests.Validation;

public sealed class ProfileCountryOptionTests
{
    [Theory]
    [InlineData(null, 31)]
    [InlineData("MX", 31)]
    [InlineData("JP", 32)]
    public void Build_HistoricalCountry_KeepsTheStoredChoiceWithoutExpandingTheCatalog(string? country, int count)
    {
        TextLocalizer localizer = new();

        IReadOnlyList<ProfileCountryOption> choices = ProfileCountryChoices.Build(country, localizer);

        Assert.Equal(count, choices.Count);
        Assert.Null(choices[0].Code);
        Assert.Single(choices, option => option.Code == country);
        Assert.Equal(count, choices.Select(option => option.Code).Distinct().Count());
    }

    [Theory]
    [InlineData(" mexico ", true)]
    [InlineData("mx", true)]
    [InlineData("México (MX)", true)]
    [InlineData("Méx", false)]
    [InlineData("MEX", false)]
    public void MatchesExactly_NameOrStoredCode_MatchesIsExactMatch(string text, bool expected)
    {
        ProfileCountryOption option = new("MX", "México");

        Assert.Equal(expected, option.IsExactMatch(text));
    }

    [Fact]
    public void MatchesExactly_NameOrStoredCode_ConfirmsIsMatching()
    {
        ProfileCountryOption option = new("MX", "México");

        Assert.True(option.IsMatching("mex"));
    }

    [Fact]
    public void MatchesExactly_NameOrStoredCode_MatchesCode()
    {
        ProfileCountryOption option = new("MX", "México");

        Assert.Equal("MX", option.Code);
    }

    [Fact]
    public void MatchesExactly_EmptyText_ConfirmsIsExactMatch()
    {
        Assert.True(new ProfileCountryOption(null, "Sin especificar").IsExactMatch(" "));
    }

    [Fact]
    public void MatchesExactly_EmptyText_RejectsIsExactMatch()
    {
        Assert.False(new ProfileCountryOption("ZA", "Sudáfrica").IsExactMatch(" "));
    }
}
