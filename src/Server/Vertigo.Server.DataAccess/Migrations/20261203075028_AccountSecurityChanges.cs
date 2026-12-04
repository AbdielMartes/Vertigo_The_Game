using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vertigo.Server.DataAccess.Migrations;

/// <inheritdoc />
public partial class _20261203075028_AccountSecurityChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PendingSecurityChanges",
            schema: "dbo",
            columns: table => new
            {
                OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CurrentEmail = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                NewEmail = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: true),
                PasswordHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                PasswordSalt = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                SecurityBinding = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                Language = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CurrentEmailVerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PendingSecurityChanges", x => x.OperationId);
                table.CheckConstraint("CK_PendingSecurityChanges_Purpose", "([NewEmail] IS NULL AND [PasswordHash] IS NOT NULL AND [PasswordSalt] IS NOT NULL\n    AND [CurrentEmailVerifiedAtUtc] IS NULL)\nOR ([NewEmail] IS NOT NULL AND [PasswordHash] IS NULL AND [PasswordSalt] IS NULL)");
            });

        migrationBuilder.CreateIndex(
            name: "IX_PendingSecurityChanges_ExpiresAtUtc",
            schema: "dbo",
            table: "PendingSecurityChanges",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_PendingSecurityChanges_PlayerId",
            schema: "dbo",
            table: "PendingSecurityChanges",
            column: "PlayerId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PendingSecurityChanges",
            schema: "dbo");
    }
}
