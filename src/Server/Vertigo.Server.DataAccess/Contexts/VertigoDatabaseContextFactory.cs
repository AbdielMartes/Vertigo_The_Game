using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vertigo.Server.DataAccess.Contexts;

public sealed class VertigoDatabaseContextFactory : IDesignTimeDbContextFactory<VertigoDatabaseContext>
{
    public VertigoDatabaseContext CreateDbContext(string[] args)
    {
        DbContextOptionsBuilder<VertigoDatabaseContext> builder = new();
        builder.UseSqlServer(options => options.MigrationsHistoryTable("__EFMigrationsHistory", "dbo"));
        return new VertigoDatabaseContext(builder.Options);
    }
}
