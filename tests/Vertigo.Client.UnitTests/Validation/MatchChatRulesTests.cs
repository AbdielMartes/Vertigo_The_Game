using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Validation;

public sealed class MatchChatRulesTests
{
    [Fact]
    public void CanSend_ExactlyThirtyCharacters_ReturnsTrue()
    {
        Assert.True(MatchChatRules.CanSend(new string('a', 30)));
    }

    [Fact]
    public void CanSend_ThirtyOneCharacters_ReturnsFalse()
    {
        Assert.False(MatchChatRules.CanSend(new string('a', 31)));
    }

    [Fact]
    public void CanSend_WhitespaceOnly_ReturnsFalse()
    {
        Assert.False(MatchChatRules.CanSend("   "));
    }

    [Theory]
    [InlineData("Hola\rAdiós")]
    [InlineData("Hola\nAdiós")]
    [InlineData("Hola\u0085Adiós")]
    [InlineData("Hola\u2028Adiós")]
    [InlineData("Hola\u2029Adiós")]
    public void CanSend_MultipleLines_ReturnsFalse(string message)
    {
        Assert.False(MatchChatRules.CanSend(message));
    }

    [Fact]
    public void CanSend_ValidShortMessage_ReturnsTrue()
    {
        Assert.True(MatchChatRules.CanSend("¡Vamos!"));
    }

    [Theory]
    [InlineData("Hola.")]
    [InlineData("Hello.")]
    [InlineData("¿Cómo estás?")]
    [InlineData("¡Buena partida!")]
    [InlineData("Mañana jugamos.")]
    [InlineData("Torre 25.")]
    [InlineData("Buena suerte :)")]
    [InlineData("I'm ready.")]
    [InlineData("Sí, vamos.")]
    [InlineData("  A  B  ")]
    [InlineData("ÁÉÍÓÚ áéíóú Ññ Üü")]
    [InlineData("¿Co\u0301mo? Me llamo Mu\u0308n\u0303oz.")]
    [InlineData("(A-B); 1, 2: :(")]
    [InlineData("select a tower")]
    public void Validate_AllowedConversation_ConfirmsIsValid(string draft)
    {
        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Hola.", "Hola.")]
    [InlineData("Hello.", "Hello.")]
    [InlineData("¿Cómo estás?", "¿Cómo estás?")]
    [InlineData("¡Buena partida!", "¡Buena partida!")]
    [InlineData("Mañana jugamos.", "Mañana jugamos.")]
    [InlineData("Torre 25.", "Torre 25.")]
    [InlineData("Buena suerte :)", "Buena suerte :)")]
    [InlineData("I'm ready.", "I'm ready.")]
    [InlineData("Sí, vamos.", "Sí, vamos.")]
    [InlineData("  A  B  ", "A  B")]
    [InlineData("ÁÉÍÓÚ áéíóú Ññ Üü", "ÁÉÍÓÚ áéíóú Ññ Üü")]
    [InlineData("¿Co\u0301mo? Me llamo Mu\u0308n\u0303oz.", "¿Cómo? Me llamo Müñoz.")]
    [InlineData("(A-B); 1, 2: :(", "(A-B); 1, 2: :(")]
    [InlineData("select a tower", "select a tower")]
    public void Validate_AllowedConversation_MatchesText(string draft, string expected)
    {
        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.Equal(expected, result.Text);
    }

    [Theory]
    [InlineData("Hola.", "Hola.")]
    [InlineData("Hello.", "Hello.")]
    [InlineData("¿Cómo estás?", "¿Cómo estás?")]
    [InlineData("¡Buena partida!", "¡Buena partida!")]
    [InlineData("Mañana jugamos.", "Mañana jugamos.")]
    [InlineData("Torre 25.", "Torre 25.")]
    [InlineData("Buena suerte :)", "Buena suerte :)")]
    [InlineData("I'm ready.", "I'm ready.")]
    [InlineData("Sí, vamos.", "Sí, vamos.")]
    [InlineData("  A  B  ", "A  B")]
    [InlineData("ÁÉÍÓÚ áéíóú Ññ Üü", "ÁÉÍÓÚ áéíóú Ññ Üü")]
    [InlineData("¿Co\u0301mo? Me llamo Mu\u0308n\u0303oz.", "¿Cómo? Me llamo Müñoz.")]
    [InlineData("(A-B); 1, 2: :(", "(A-B); 1, 2: :(")]
    [InlineData("select a tower", "select a tower")]
    public void Validate_AllowedConversation_MatchesResult(string draft, string expected)
    {
        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.Equal(expected.Length, result.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello\tthere")]
    [InlineData("hello\u0000")]
    [InlineData("hello\u007f")]
    [InlineData("hola\n")]
    [InlineData("hola\u00a0")]
    [InlineData("hola\u200b")]
    [InlineData("hola\u202e")]
    [InlineData("hola\u2066")]
    [InlineData("K")]
    [InlineData("Α")]
    [InlineData("ß")]
    [InlineData("hola\u0301\u0301")]
    [InlineData("😀")]
    [InlineData("<b>Hola</b>")]
    [InlineData("{a} [b] \\ | / @ +")]
    [InlineData("abcdefghijklmnopqrstuvwxyz12345")]
    public void Validate_InvalidPaste_RejectsIsValid(string? draft)
    {
        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(null, ServiceMessageKeys.ChatEmpty)]
    [InlineData("", ServiceMessageKeys.ChatEmpty)]
    [InlineData("   ", ServiceMessageKeys.ChatEmpty)]
    [InlineData("hello\tthere", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hello\u0000", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hello\u007f", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hola\n", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hola\u00a0", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hola\u200b", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hola\u202e", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hola\u2066", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("K", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("Α", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("ß", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("hola\u0301\u0301", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("😀", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("<b>Hola</b>", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("{a} [b] \\ | / @ +", ServiceMessageKeys.ChatInvalidCharacters)]
    [InlineData("abcdefghijklmnopqrstuvwxyz12345", ServiceMessageKeys.ChatTooLong)]
    public void Validate_InvalidPaste_MatchesMessageKey(string? draft, string key)
    {
        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.Equal(key, result.MessageKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello\tthere")]
    [InlineData("hello\u0000")]
    [InlineData("hello\u007f")]
    [InlineData("hola\n")]
    [InlineData("hola\u00a0")]
    [InlineData("hola\u200b")]
    [InlineData("hola\u202e")]
    [InlineData("hola\u2066")]
    [InlineData("K")]
    [InlineData("Α")]
    [InlineData("ß")]
    [InlineData("hola\u0301\u0301")]
    [InlineData("😀")]
    [InlineData("<b>Hola</b>")]
    [InlineData("{a} [b] \\ | / @ +")]
    [InlineData("abcdefghijklmnopqrstuvwxyz12345")]
    public void Validate_InvalidPaste_LeavesTextEmpty(string? draft)
    {
        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.Empty(result.Text);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void Validate_DecomposedAccentedLetters_MatchesIsValid(int count, bool accepted)
    {
        string draft = " " + string.Concat(Enumerable.Repeat("a\u0301", count)) + " ";

        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.Equal(accepted, result.IsValid);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(29)]
    [InlineData(30)]
    [InlineData(31)]
    public void Validate_DecomposedAccentedLetters_MatchesResult(int count)
    {
        string draft = " " + string.Concat(Enumerable.Repeat("a\u0301", count)) + " ";

        ChatValidation result = MatchChatRules.Validate(draft);

        Assert.Equal(count, result.Length);
    }

    [Fact]
    public void Validate_MalformedSurrogateAndExtremelyLargeInput_MatchesMessageKey()
    {
        Assert.Equal(ServiceMessageKeys.ChatInvalidCharacters,
            MatchChatRules.Validate(new string((char)0xd800, 1)).MessageKey);
    }

    [Fact]
    public void Validate_MalformedSurrogateAndExtremelyLargeInput_MatchesResultMessageKey()
    {
        _ = MatchChatRules.Validate(new string((char)0xd800, 1)).MessageKey;
        ChatValidation result = MatchChatRules.Validate(new string('x', 200_000));

        Assert.Equal(ServiceMessageKeys.ChatTooLong, result.MessageKey);
    }

    [Fact]
    public void Validate_MalformedSurrogateAndExtremelyLargeInput_LeavesUnsetResult()
    {
        _ = MatchChatRules.Validate(new string((char)0xd800, 1)).MessageKey;
        ChatValidation result = MatchChatRules.Validate(new string('x', 200_000));

        Assert.Null(result.Length);
    }
}
