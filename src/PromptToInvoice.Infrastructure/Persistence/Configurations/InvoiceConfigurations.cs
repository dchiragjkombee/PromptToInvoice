using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PromptToInvoice.Domain.Ai;
using PromptToInvoice.Domain.Clients;
using PromptToInvoice.Domain.Invoices;
using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.ToTable("Invoices");
        b.HasKey(x => x.Id);

        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);

        // CLI-05: a client with invoices cannot be deleted. AUTH-05: the client belongs to the same user.
        b.HasOne<Client>().WithMany()
            .HasForeignKey(x => new { x.UserId, x.ClientId })
            .HasPrincipalKey(x => new { x.UserId, x.Id })
            .OnDelete(DeleteBehavior.NoAction);
        b.HasOne<AiSession>().WithMany().HasForeignKey(x => x.AiSessionId).OnDelete(DeleteBehavior.NoAction);

        b.Property(x => x.InvoiceNumber).HasColumnType("varchar(20)");
        b.Property(x => x.PoNumber).HasMaxLength(50);
        b.Property(x => x.Currency).HasColumnType("char(3)").IsRequired();
        b.HasOne<Currency>().WithMany().HasForeignKey(x => x.Currency).OnDelete(DeleteBehavior.NoAction);
        b.Property(x => x.TaxPercent).HasPrecision(5, 2);
        b.Property(x => x.Terms).HasMaxLength(1000);
        b.Property(x => x.Notes).HasMaxLength(2000);

        b.Property(x => x.SellerName).HasMaxLength(200);
        b.Property(x => x.SellerAddress).HasMaxLength(500);
        b.Property(x => x.SellerEmail).HasMaxLength(256);
        b.Property(x => x.SellerPhone).HasMaxLength(50);
        b.Property(x => x.SellerTaxNumber).HasMaxLength(50);
        b.Property(x => x.SellerBankDetails).HasMaxLength(1000);
        // Same collation as Clients.Name: usp_Invoice_Search returns one or the other in one column.
        b.Property(x => x.BuyerName).HasMaxLength(200).UseCollation(ClientConfiguration.NameCollation);
        b.Property(x => x.BuyerEmail).HasMaxLength(256);
        b.Property(x => x.BuyerAddress).HasMaxLength(500);
        b.Property(x => x.BuyerTaxId).HasMaxLength(50);

        b.Property(x => x.RowVersion).IsRowVersion();

        // INV-13: soft-deleted Drafts are hidden everywhere.
        b.HasQueryFilter(QueryFilters.SoftDelete, x => !x.IsDeleted);

        // AUTH-05: a line item belongs to the same user as its invoice.
        b.HasMany(x => x.LineItems).WithOne()
            .HasForeignKey(x => new { x.UserId, x.InvoiceId })
            .HasPrincipalKey(x => new { x.UserId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.UserId, x.InvoiceNumber })
            .IsUnique()
            .HasFilter("[InvoiceNumber] IS NOT NULL");
        b.HasIndex(x => new { x.UserId, x.Status, x.DueDate });
        b.HasIndex(x => new { x.UserId, x.ClientId });
        b.HasIndex(x => new { x.UserId, x.Currency, x.IssueDate });
    }
}

internal sealed class InvoiceLineItemConfiguration : IEntityTypeConfiguration<InvoiceLineItem>
{
    public void Configure(EntityTypeBuilder<InvoiceLineItem> b)
    {
        b.ToTable("InvoiceLineItems");
        b.HasKey(x => x.Id);
        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(18, 4);
        b.Property(x => x.TaxPercent).HasPrecision(5, 2);
    }
}

internal sealed class InvoiceNumberSequenceConfiguration : IEntityTypeConfiguration<InvoiceNumberSequence>
{
    public void Configure(EntityTypeBuilder<InvoiceNumberSequence> b)
    {
        b.ToTable("InvoiceNumberSequences");
        b.HasKey(x => new { x.UserId, x.Year });
        b.Property(x => x.UserId).HasMaxLength(450);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
