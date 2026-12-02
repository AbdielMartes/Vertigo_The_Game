using Microsoft.EntityFrameworkCore.Migrations;
using Vertigo.Server.DataAccess.Sql;

namespace Vertigo.Server.DataAccess.Migrations;

public partial class _20261201081210_InitialVertigoSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(InitialSchema.Apply());
        migrationBuilder.Sql(InitialSchema.Inspect(allowHistorical: false));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("Restore the pre-migration backup to roll back the initial schema.");
    }
}
