namespace Vertigo.Server.Matchmaking.Tests.Persistence;

internal sealed class SqlServerFactAttribute : FactAttribute
{
    internal const string ConnectionKey = "VERTIGO_TEST_SCHEMA_SQL";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionKey)))
        {
            Skip = $"Set {ConnectionKey} to an administrative connection to a disposable SQL Server.";
        }
    }
}
