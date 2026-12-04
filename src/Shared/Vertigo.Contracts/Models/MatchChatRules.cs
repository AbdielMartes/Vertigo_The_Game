using System.Text;
using Vertigo.Contracts.Faults;

namespace Vertigo.Contracts.Models;

public static class MatchChatRules
{
    public const int MaximumLength = 30;
    public const int MaximumInputLength = 256;
    private const string SpanishLetters = "ÁÉÍÓÚÜÑáéíóúüñ";
    private const string Punctuation = " .,;:¿?¡!-'()";
    private const string CombiningMarks = "\u0301\u0303\u0308";

    public static bool CanSend(string? message)
    {
        return Validate(message).IsValid;
    }

    public static ChatValidation Validate(string? message)
    {
        ChatValidation validation;
        if (string.IsNullOrEmpty(message))
        {
            validation = new(string.Empty, 0, ServiceMessageKeys.ChatEmpty);
        }
        else if (message.Length > MaximumInputLength)
        {
            validation = new(string.Empty, null, ServiceMessageKeys.ChatTooLong);
        }
        else
        {
            validation = ValidateShortMessage(message);
        }

        return validation;
    }

    private static ChatValidation ValidateShortMessage(string message)
    {
        ChatValidation validation;
        if (message.Any(char.IsSurrogate))
        {
            validation = new(string.Empty, message.Length, ServiceMessageKeys.ChatInvalidCharacters);
        }
        else
        {
            string normalized = message.Normalize(NormalizationForm.FormC).Trim(' ');
            if (message.Any(character => !IsAllowed(character) && !CombiningMarks.Contains(character))
                || normalized.Any(character => !IsAllowed(character)))
            {
                validation = new(string.Empty, normalized.Length, ServiceMessageKeys.ChatInvalidCharacters);
            }
            else if (normalized.Length > MaximumLength)
            {
                validation = new(string.Empty, normalized.Length, ServiceMessageKeys.ChatTooLong);
            }
            else if (normalized.Length == 0)
            {
                validation = new(string.Empty, 0, ServiceMessageKeys.ChatEmpty);
            }
            else
            {
                validation = new(normalized, normalized.Length, string.Empty);
            }
        }

        return validation;
    }

    private static bool IsAllowed(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || SpanishLetters.Contains(character) || Punctuation.Contains(
            character);
    }
}
