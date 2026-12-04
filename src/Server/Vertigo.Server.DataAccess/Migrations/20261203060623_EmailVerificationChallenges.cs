using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vertigo.Server.DataAccess.Migrations;

/// <inheritdoc />
public partial class _20261203060623_EmailVerificationChallenges : Migration
{
    private static readonly string[] AccountIndexColumns = ["Purpose", "AccountId", "IssuedAtUtc"];
    private static readonly string[] OperationIndexColumns = ["Purpose", "OperationId", "IssuedAtUtc"];
    private static readonly string[] RecipientIndexColumns = ["Purpose", "RecipientKey", "IssuedAtUtc"];
    private static readonly string[] SourceIndexColumns = ["SourceKey", "IssuedAtUtc"];
    private static readonly string[] OpenOperationIndexColumns = ["Purpose", "OperationId"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EmailVerificationChallenges",
            schema: "dbo",
            columns: table => new
            {
                ChallengeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Purpose = table.Column<byte>(type: "tinyint", nullable: false),
                OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RecipientKey = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                SourceKey = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                Verifier = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastFailedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ConsumedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                FailedAttempts = table.Column<int>(type: "int", nullable: false),
                State = table.Column<byte>(type: "tinyint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmailVerificationChallenges", x => x.ChallengeId);
                table.CheckConstraint("CK_EmailVerification_Attempts", "[FailedAttempts] BETWEEN 0 AND 5");
                table.CheckConstraint("CK_EmailVerification_Consumed", "([State] = 2 AND [ConsumedAtUtc] IS NOT NULL) OR ([State] <> 2 AND [ConsumedAtUtc] IS NULL)");
                table.CheckConstraint("CK_EmailVerification_Purpose", "[Purpose] BETWEEN 0 AND 4");
                table.CheckConstraint("CK_EmailVerification_State", "[State] BETWEEN 0 AND 3");
                table.CheckConstraint("CK_EmailVerification_Times", "[ExpiresAtUtc] > [IssuedAtUtc]");
            });

        migrationBuilder.CreateIndex(
            name: "IX_EmailVerification_Account",
            schema: "dbo",
            table: "EmailVerificationChallenges",
            columns: AccountIndexColumns,
            filter: "[AccountId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_EmailVerification_Expiration",
            schema: "dbo",
            table: "EmailVerificationChallenges",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_EmailVerification_Operation",
            schema: "dbo",
            table: "EmailVerificationChallenges",
            columns: OperationIndexColumns);

        migrationBuilder.CreateIndex(
            name: "IX_EmailVerification_Recipient",
            schema: "dbo",
            table: "EmailVerificationChallenges",
            columns: RecipientIndexColumns);

        migrationBuilder.CreateIndex(
            name: "IX_EmailVerification_Source",
            schema: "dbo",
            table: "EmailVerificationChallenges",
            columns: SourceIndexColumns);

        migrationBuilder.CreateIndex(
            name: "UX_EmailVerification_OpenOperation",
            schema: "dbo",
            table: "EmailVerificationChallenges",
            columns: OpenOperationIndexColumns,
            unique: true,
            filter: "[State] IN (0,1)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EmailVerificationChallenges",
            schema: "dbo");
    }
}
