namespace Vertigo.Server.Matchmaking.Tests.Email.Integration;

internal sealed class MailpitTheoryAttribute : TheoryAttribute
{
    internal const string EnableKey = "VERTIGO_TEST_MAILPIT";

    public MailpitTheoryAttribute(bool requiresSql = false)
    {
        if (!string.Equals(Environment.GetEnvironmentVariable(EnableKey), "1", StringComparison.Ordinal))
        {
            Skip = $"Set {EnableKey}=1 to test a local Mailpit instance.";
        }
        else if (requiresSql)
        {
            Skip = new Persistence.SqlServerFactAttribute().Skip;
        }
    }
}
