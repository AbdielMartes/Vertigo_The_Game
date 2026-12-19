using System;

namespace Vertigo.Contracts.Models;

public static class LobbyCodeRules
{
    public const int Length = 6;
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static bool TryNormalize(string? input, out string code)
    {
        string trimmed = (input ?? string.Empty).Trim();
        bool isValid = trimmed.Length == Length && AreCharactersValid(trimmed);
        code = isValid ? trimmed.ToUpperInvariant() : string.Empty;
        return isValid;
    }

    public static bool AreCharactersValid(ReadOnlySpan<char> input)
    {
        bool isValid = true;
        foreach (char character in input)
        {
            if (!char.IsAscii(character) || !Alphabet.Contains(char.ToUpperInvariant(character)))
            {
                isValid = false;
                break;
            }
        }

        return isValid;
    }
}
