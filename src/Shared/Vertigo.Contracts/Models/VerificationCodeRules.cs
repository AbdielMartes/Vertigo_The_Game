using System.Diagnostics.CodeAnalysis;

namespace Vertigo.Contracts.Models;

public static class VerificationCodeRules
{
    public const int Length = 6;

    public static bool HasValidFormat([NotNullWhen(true)] string? code)
    {
        return code is { Length: Length } && code.All(char.IsAsciiDigit);
    }
}
