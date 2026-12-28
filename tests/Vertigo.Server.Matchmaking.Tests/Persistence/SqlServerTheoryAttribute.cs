namespace Vertigo.Server.Matchmaking.Tests.Persistence;

internal sealed class SqlServerTheoryAttribute : TheoryAttribute
{
    public SqlServerTheoryAttribute()
    {
        Skip = new SqlServerFactAttribute().Skip;
    }
}
