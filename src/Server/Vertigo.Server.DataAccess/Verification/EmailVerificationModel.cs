using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Vertigo.Server.DataAccess.Verification;

internal sealed class EmailVerificationModel : IEntityTypeConfiguration<EmailVerificationChallenge>
{
    public void Configure(EntityTypeBuilder<EmailVerificationChallenge> challenge)
    {
        challenge.ToTable("EmailVerificationChallenges", table =>
        {
            table.HasCheckConstraint("CK_EmailVerification_Purpose", "[Purpose] BETWEEN 0 AND 4");
            table.HasCheckConstraint("CK_EmailVerification_State", "[State] BETWEEN 0 AND 3");
            table.HasCheckConstraint("CK_EmailVerification_Times", "[ExpiresAtUtc] > [IssuedAtUtc]");
            table.HasCheckConstraint("CK_EmailVerification_Attempts", "[FailedAttempts] BETWEEN 0 AND 5");
            table.HasCheckConstraint("CK_EmailVerification_Consumed",
                "([State] = 2 AND [ConsumedAtUtc] IS NOT NULL) OR ([State] <> 2 AND [ConsumedAtUtc] IS NULL)");
        });
        challenge.HasKey(row => row.ChallengeId);
        challenge.Property(row => row.ChallengeId).ValueGeneratedNever();
        challenge.Property(row => row.Purpose).HasConversion<byte>();
        challenge.Property(row => row.State).HasConversion<byte>();
        challenge.Property(row => row.RecipientKey).IsUnicode(false).IsFixedLength()
            .HasMaxLength(EmailVerificationPolicy.DigestTextLength);
        challenge.Property(row => row.SourceKey).IsUnicode(false).IsFixedLength()
            .HasMaxLength(EmailVerificationPolicy.DigestTextLength);
        challenge.Property(row => row.Verifier).IsFixedLength().HasMaxLength(EmailVerificationPolicy.DigestLength);
        ConfigureIndexes(challenge);
    }

    private static void ConfigureIndexes(EntityTypeBuilder<EmailVerificationChallenge> challenge)
    {
        challenge.HasIndex(row => new { row.Purpose, row.OperationId, row.IssuedAtUtc })
            .HasDatabaseName("IX_EmailVerification_Operation");
        challenge.HasIndex(row => new { row.Purpose, row.OperationId }, "UX_EmailVerification_OpenOperation")
            .IsUnique().HasFilter("[State] IN (0,1)");
        challenge.HasIndex(row => new { row.Purpose, row.RecipientKey, row.IssuedAtUtc })
            .HasDatabaseName("IX_EmailVerification_Recipient");
        challenge.HasIndex(row => new { row.Purpose, row.AccountId, row.IssuedAtUtc })
            .HasDatabaseName("IX_EmailVerification_Account").HasFilter("[AccountId] IS NOT NULL");
        challenge.HasIndex(row => new { row.SourceKey, row.IssuedAtUtc })
            .HasDatabaseName("IX_EmailVerification_Source");
        challenge.HasIndex(row => row.ExpiresAtUtc).HasDatabaseName("IX_EmailVerification_Expiration");
    }
}
