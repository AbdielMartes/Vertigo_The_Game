using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vertigo.Server.DataAccess.Migrations;

/// <inheritdoc />
public partial class _20261203070720_VerifiedAccountAccess : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE dbo.Players SET IsEmailVerified = 0 WHERE IsEmailVerified = 1;
            UPDATE dbo.SessionTokens SET IsRevoked = 1 WHERE IsRevoked = 0;
            """);

        migrationBuilder.CreateTable(
            name: "PendingAccess",
            schema: "dbo",
            columns: table => new
            {
                OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Purpose = table.Column<byte>(type: "tinyint", nullable: false),
                PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Username = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Email = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                PasswordSalt = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                SecurityBinding = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: true),
                Language = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PendingAccess", x => x.OperationId);
                table.CheckConstraint("CK_PendingAccess_Purpose", "([Purpose] = 0 AND [PlayerId] IS NULL AND [PasswordHash] IS NOT NULL\n    AND [PasswordSalt] IS NOT NULL AND [SecurityBinding] IS NULL)\nOR ([Purpose] = 1 AND [PlayerId] IS NOT NULL AND [PasswordHash] IS NULL\n    AND [PasswordSalt] IS NULL AND [SecurityBinding] IS NOT NULL)");
            });

        migrationBuilder.CreateTable(
            name: "TrustedDevices",
            schema: "dbo",
            columns: table => new
            {
                PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CredentialKey = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                SecurityBinding = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TrustedDevices", x => new { x.PlayerId, x.CredentialKey });
                table.ForeignKey(
                    name: "FK_TrustedDevices_Players_PlayerId",
                    column: x => x.PlayerId,
                    principalSchema: "dbo",
                    principalTable: "Players",
                    principalColumn: "PlayerId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PendingAccess_ExpiresAtUtc",
            schema: "dbo",
            table: "PendingAccess",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_TrustedDevices_ExpiresAtUtc",
            schema: "dbo",
            table: "TrustedDevices",
            column: "ExpiresAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PendingAccess",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "TrustedDevices",
            schema: "dbo");
    }
}
