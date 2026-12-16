using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ridesharing.Monolith.Users.Domain;

namespace Ridesharing.Monolith.Users.Infrastructure.Postgres.Tables;

public sealed class UserTableConfiguration
    : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(EntityTypeBuilder<UserEntity> builder)
    {
        builder.ToTable("users");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id");

        builder.Property(x => x.UserName)
            .HasColumnName("username")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.NormalizedUserName)
            .HasColumnName("normalized_username")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.Email)
            .HasColumnName("email")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.NormalizedEmail)
            .HasColumnName("normalized_email")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Surname)
            .HasColumnName("surname")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.RegisteredAtUtc)
            .HasColumnName("registered_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.PasswordHash)
            .HasColumnName("password_hash");

        builder.Property(x => x.SecurityStamp)
            .HasColumnName("security_stamp");

        builder.Property(x => x.ConcurrencyStamp)
            .HasColumnName("concurrency_stamp")
            .IsConcurrencyToken();

        builder.Property(x => x.EmailConfirmed)
            .HasColumnName("email_confirmed");

        builder.Property(x => x.PhoneNumber)
            .HasColumnName("phone_number");

        builder.Property(x => x.PhoneNumberConfirmed)
            .HasColumnName("phone_number_confirmed");

        builder.Property(x => x.TwoFactorEnabled)
            .HasColumnName("two_factor_enabled");

        builder.Property(x => x.LockoutEnd)
            .HasColumnName("lockout_end");

        builder.Property(x => x.LockoutEnabled)
            .HasColumnName("lockout_enabled");

        builder.Property(x => x.AccessFailedCount)
            .HasColumnName("access_failed_count");

        builder.HasIndex(x => x.NormalizedUserName)
            .IsUnique()
            .HasDatabaseName("username_unique_index");

        builder.HasIndex(x => x.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName("email_unique_index");
    }
}