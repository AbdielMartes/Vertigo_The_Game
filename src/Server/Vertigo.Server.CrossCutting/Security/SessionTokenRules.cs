namespace Vertigo.Server.CrossCutting.Security;

public static class SessionTokenRules
{
    public const int ByteLength = 32;
    public const int EncodedLength = ByteLength * 2;

    public static bool HasValidFormat(string? token)
    {
        return token is not null && token.Length == EncodedLength && token.All(char.IsAsciiHexDigit);
    }
}
