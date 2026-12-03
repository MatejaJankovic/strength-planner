using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrengthPlanner.Infrastructure.Identity;

namespace StrengthPlanner.Infrastructure.Persistence.Configurations;

/// <summary>
/// The table of passkeys, mapped here instead of by raising Identity's schema version. The version is read from
/// the application's services, which the contexts of tests do not have, so they would build another model; and the
/// newer version also narrows columns of other tables. Mapped like this, the table is the one that version would
/// make, in every context, and nothing else changes.
///
/// No ownership filter: signing in looks a passkey up before anyone is signed in, and every query of this table
/// names the account (<c>UserManager</c> does), like the table of sign-ins.
/// </summary>
internal sealed class PasskeyConfiguration : IEntityTypeConfiguration<IdentityUserPasskey<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserPasskey<Guid>> builder)
    {
        builder.ToTable("AspNetUserPasskeys");
        builder.HasKey(passkey => passkey.CredentialId);
        builder.Property(passkey => passkey.CredentialId).HasMaxLength(1024);
        builder.OwnsOne(passkey => passkey.Data).ToJson();
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(passkey => passkey.UserId)
            .IsRequired();
    }
}
