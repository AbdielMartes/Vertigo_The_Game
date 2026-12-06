using Vertigo.Server.Matchmaking.Chat.Services;

namespace Vertigo.Server.Matchmaking.Tests.Chat;

public sealed class ChatLanguageFilterTests
{
    private readonly ChatLanguageFilter _filter = new();

    [Theory]
    [InlineData("MÍERDA")]
    [InlineData("mier\u200Bda")]
    [InlineData("p.u.t.0")]
    [InlineData("¡Chíngate!")]
    [InlineData("hijo, de  perra")]
    [InlineData("SH1T.")]
    [InlineData("(FUCK!)")]
    [InlineData("hija de perra")]
    [InlineData("co\u006E\u0303o")]
    public void ContainsBlockedLanguage_CommonVariations_NormalizesBeforeMatching(string text)
    {
        Assert.True(_filter.HasBlockedLanguage(text));
    }

    [Theory]
    [InlineData("El diputado colocó su carta.")]
    [InlineData("Pasa por el cono.")]
    [InlineData("We are building a classic tower.")]
    [InlineData("Mi jugada usa 15, 21 y 43.")]
    [InlineData("The compass is ready.")]
    [InlineData("Select a tower.")]
    [InlineData("Un diseño impecable.")]
    public void ContainsBlockedLanguage_SubstringsAndOrdinaryMessages_AllowsText(string text)
    {
        Assert.False(_filter.HasBlockedLanguage(text));
    }

    [Theory]
    [InlineData("torre 51", true)]
    [InlineData("torre si", false)]
    [InlineData("a.b", true)]
    public void HasBlockedLanguage_NumericTermsAndPhrases_PreservesBoundaries(string text, bool expected)
    {
        ChatLanguageFilter custom = new(["torre 51", "a b"]);

        bool blocked = custom.HasBlockedLanguage(text);

        Assert.Equal(expected, blocked);
    }

    [Theory]
    [InlineData("Usó la frase, prohibida.", true)]
    [InlineData("mierda", false)]
    public void HasBlockedLanguage_CustomTerms_ReplacesDefaults(string text, bool expected)
    {
        ChatLanguageFilter custom = new(["frase prohibida", " ", "FRASE PROHIBIDA"]);

        bool blocked = custom.HasBlockedLanguage(text);

        Assert.Equal(expected, blocked);
    }

    [Fact]
    public void HasBlockedLanguage_OnlyBlankCustomTerms_UsesDefaults()
    {
        ChatLanguageFilter custom = new([" "]);

        bool blocked = custom.HasBlockedLanguage("mierda");

        Assert.True(blocked);
    }
}
