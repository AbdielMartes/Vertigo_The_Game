namespace Vertigo.Server.Matchmaking.Tests.Email.Integration;

internal sealed class MailpitFactAttribute : FactAttribute
{
    internal const string EnableKey = "VERTIGO_TEST_MAILPIT";

    public MailpitFactAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable(EnableKey), "1", StringComparison.Ordinal))
        {
            Skip = $"Set {EnableKey}=1 to test a local Mailpit instance.";
        }
    }
}
