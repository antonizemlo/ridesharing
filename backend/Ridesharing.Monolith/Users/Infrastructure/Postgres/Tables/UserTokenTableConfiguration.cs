using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ridesharing.Monolith.Users.Infrastructure.Postgres.Tables;

public sealed class UserTokenTableConfiguration
    : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(
        EntityTypeBuilder<IdentityUserToken<Guid>> builder)
    {
        builder.ToTable("user_tokens");

        builder.HasKey(x => new
        {
            x.UserId,
            x.LoginProvider,
            x.Name
        });

        builder.Property(x => x.UserId)
            .HasColumnName("user_id");

        builder.Property(x => x.LoginProvider)
            .HasColumnName("login_provider")
            .HasMaxLength(128);

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .HasMaxLength(128);

        builder.Property(x => x.Value)
            .HasColumnName("value");
    }
}