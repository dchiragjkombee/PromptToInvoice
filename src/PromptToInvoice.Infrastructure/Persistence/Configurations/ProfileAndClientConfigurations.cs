using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PromptToInvoice.Domain.Clients;
using PromptToInvoice.Domain.Profiles;
using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Infrastructure.Persistence.Configurations;

internal sealed class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> b)
    {
        b.ToTable("Currencies");
        b.HasKey(x => x.Code);
        b.Property(x => x.Code).HasColumnType("char(3)");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.HasData(CurrencySeed.All);
    }
}

internal sealed class BusinessProfileConfiguration : IEntityTypeConfiguration<BusinessProfile>
{
    public void Configure(EntityTypeBuilder<BusinessProfile> b)
    {
        b.ToTable("BusinessProfiles");
        b.HasKey(x => x.Id);

        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.HasIndex(x => x.UserId).IsUnique(); // one profile per user in the MVP
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);

        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Address).HasMaxLength(500).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.TaxNumber).HasMaxLength(50);
        b.Property(x => x.BankDetails).HasMaxLength(1000);
        b.Property(x => x.DefaultCurrency).HasColumnType("char(3)").IsRequired();
        b.HasOne<Currency>().WithMany().HasForeignKey(x => x.DefaultCurrency).OnDelete(DeleteBehavior.NoAction);
        b.Property(x => x.DefaultTermsText).HasMaxLength(1000);
        b.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired();
        b.Property(x => x.AccentColor).HasColumnType("char(7)").IsRequired();
        b.Property(x => x.LogoContentType).HasColumnType("varchar(50)");
    }
}

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    /// <summary>
    /// Ignores upper and lower case (CLI-06). SQL Server's default also ignores emoji and some scripts,
    /// so different names would count as the same.
    /// </summary>
    public const string NameCollation = "Latin1_General_100_CI_AS_SC";

    public void Configure(EntityTypeBuilder<Client> b)
    {
        b.ToTable("Clients");
        b.HasKey(x => x.Id);

        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);

        b.Property(x => x.Name).HasMaxLength(200).UseCollation(NameCollation).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.TaxId).HasMaxLength(50);
        b.Property(x => x.Currency).HasColumnType("char(3)");
        b.HasOne<Currency>().WithMany().HasForeignKey(x => x.Currency).OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => new { x.UserId, x.Name }).IsUnique(); // CLI-06
    }
}
