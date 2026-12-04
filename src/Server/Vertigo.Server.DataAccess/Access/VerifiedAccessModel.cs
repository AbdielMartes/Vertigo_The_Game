using Microsoft.EntityFrameworkCore;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;

namespace Vertigo.Server.DataAccess.Access;

internal static class VerifiedAccessModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PendingAccess>(pending =>
        {
            pending.ToTable("PendingAccess", table => table.HasCheckConstraint("CK_PendingAccess_Purpose", """
                ([Purpose] = 0 AND [PlayerId] IS NULL AND [PasswordHash] IS NOT NULL
                    AND [PasswordSalt] IS NOT NULL AND [SecurityBinding] IS NULL)
                OR ([Purpose] = 1 AND [PlayerId] IS NOT NULL AND [PasswordHash] IS NULL
                    AND [PasswordSalt] IS NULL AND [SecurityBinding] IS NOT NULL)
                """));
            pending.HasKey(row => row.OperationId);
            pending.Property(row => row.OperationId).ValueGeneratedNever();
            pending.Property(row => row.Purpose).HasConversion<byte>();
            pending.Property(row => row.Username).HasMaxLength(RegistrationRules.UsernameMaximumLength);
            pending.Property(row => row.Email).HasMaxLength(RegistrationRules.EmailMaximumLength);
            pending.Property(row => row.PasswordHash).HasMaxLength(VertigoDatabaseContext.PasswordHashMaximumLength);
            pending.Property(row => row.PasswordSalt).HasMaxLength(VertigoDatabaseContext.PasswordSaltMaximumLength);
            pending.Property(row => row.SecurityBinding).HasMaxLength(VertigoDatabaseContext.SecurityBindingLength)
                .IsFixedLength();
            pending.Property(row => row.Language).HasMaxLength(2).IsUnicode(false);
            pending.HasIndex(row => row.ExpiresAtUtc);
        });

        modelBuilder.Entity<TrustedDevice>(trust =>
        {
            trust.ToTable("TrustedDevices");
            trust.HasKey(row => new { row.PlayerId, row.CredentialKey });
            trust.Property(row => row.CredentialKey).HasMaxLength(VertigoDatabaseContext.CredentialKeyLength)
                .IsUnicode(false).IsFixedLength();
            trust.Property(row => row.SecurityBinding).HasMaxLength(VertigoDatabaseContext.SecurityBindingLength)
                .IsFixedLength();
            trust.HasIndex(row => row.ExpiresAtUtc);
            trust.HasOne<Player>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
