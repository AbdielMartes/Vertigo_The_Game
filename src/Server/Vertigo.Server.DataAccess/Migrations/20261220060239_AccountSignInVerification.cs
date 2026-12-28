using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vertigo.Server.DataAccess.Migrations;

/// <inheritdoc />
public partial class _20261220060239_AccountSignInVerification : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TrustedDevices",
            schema: "dbo");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LastSignInVerifiedAtUtc",
            schema: "dbo",
            table: "Players",
            type: "datetimeoffset",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LastSignInVerifiedAtUtc",
            schema: "dbo",
            table: "Players");

        migrationBuilder.CreateTable(
            name: "TrustedDevices",
            schema: "dbo",
            columns: table => new
            {
                PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CredentialKey = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                SecurityBinding = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false)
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
            name: "IX_TrustedDevices_ExpiresAtUtc",
            schema: "dbo",
            table: "TrustedDevices",
            column: "ExpiresAtUtc");
    }
}
