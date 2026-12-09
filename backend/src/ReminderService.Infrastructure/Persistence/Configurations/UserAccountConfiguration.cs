using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReminderService.Domain.Entities;

namespace ReminderService.Infrastructure.Persistence.Configurations;

internal sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    internal const string UniqueEmailIndex = "ux_user_accounts_email";
    internal const string EmailCollation = "email_case_insensitive";

    public void Configure(EntityTypeBuilder<UserAccount> builder)
    {
        builder.ToTable("user_accounts");
        builder.HasKey(account => account.UserId);
        builder.Property(account => account.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(account => account.Email).HasColumnName("email").UseCollation(EmailCollation).IsRequired();
        builder.Property(account => account.PasswordHash).HasColumnName("password_hash").IsRequired();

        builder.HasOne<User>().WithOne().HasForeignKey<UserAccount>(account => account.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(account => account.Email).HasDatabaseName(UniqueEmailIndex).IsUnique();
    }
}
