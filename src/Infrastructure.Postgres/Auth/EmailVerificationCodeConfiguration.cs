using LsBack.Domain.Auth;
using LsBack.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LsBack.Infrastructure.Postgres.Auth;

public sealed class EmailVerificationCodeConfiguration : IEntityTypeConfiguration<EmailVerificationCode>
{
    public void Configure(EntityTypeBuilder<EmailVerificationCode> builder)
    {
        builder.ToTable(
            "email_verification_codes",
            table => table.HasCheckConstraint(
                "ck_evc_status", "status IN ('active','used','superseded')"));

        builder.HasKey(code => code.Id);

        builder.Property(code => code.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(code => code.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(code => code.CodeHash)
            .HasColumnName("code_hash")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(code => code.Status)
            .HasColumnName("status")
            .HasColumnType("text")
            .HasConversion(
                status => status.ToString().ToLowerInvariant(),
                value => Enum.Parse<VerificationCodeStatus>(value, ignoreCase: true))
            .HasDefaultValue(VerificationCodeStatus.Active)
            .IsRequired();

        builder.Property(code => code.Attempts)
            .HasColumnName("attempts")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(code => code.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(code => code.ExpiresAt)
            .HasColumnName("expires_at")
            .IsRequired();

        builder.Property(code => code.UsedAt)
            .HasColumnName("used_at");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(code => code.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(code => code.UserId)
            .HasDatabaseName("ux_evc_one_active_per_user")
            .IsUnique()
            .HasFilter("status = 'active'");

        builder.HasIndex(code => new { code.UserId, code.CreatedAt })
            .HasDatabaseName("ix_evc_user_created");
    }
}
