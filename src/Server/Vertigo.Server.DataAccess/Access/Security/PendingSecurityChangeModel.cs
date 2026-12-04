using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Contexts;

namespace Vertigo.Server.DataAccess.Access.Security;

internal sealed class PendingSecurityChangeModel : IEntityTypeConfiguration<PendingSecurityChange>
{
    public void Configure(EntityTypeBuilder<PendingSecurityChange> change)
    {
        change.ToTable("PendingSecurityChanges", table => table.HasCheckConstraint("CK_PendingSecurityChanges_Purpose",
            """
            ([NewEmail] IS NULL AND [PasswordHash] IS NOT NULL AND [PasswordSalt] IS NOT NULL
                AND [CurrentEmailVerifiedAtUtc] IS NULL)
            OR ([NewEmail] IS NOT NULL AND [PasswordHash] IS NULL AND [PasswordSalt] IS NULL)
            """));
        change.HasKey(row => row.OperationId);
        change.Property(row => row.OperationId).ValueGeneratedNever();
        change.Property(row => row.CurrentEmail).HasMaxLength(RegistrationRules.EmailMaximumLength);
        change.Property(row => row.NewEmail).HasMaxLength(RegistrationRules.EmailMaximumLength);
        change.Property(row => row.PasswordHash).HasMaxLength(VertigoDatabaseContext.PasswordHashMaximumLength);
        change.Property(row => row.PasswordSalt).HasMaxLength(VertigoDatabaseContext.PasswordSaltMaximumLength);
        change.Property(row => row.SecurityBinding).HasMaxLength(VertigoDatabaseContext.SecurityBindingLength)
            .IsFixedLength();
        change.Property(row => row.Language).HasMaxLength(2).IsUnicode(false);
        change.HasIndex(row => row.PlayerId);
        change.HasIndex(row => row.ExpiresAtUtc);
    }
}
