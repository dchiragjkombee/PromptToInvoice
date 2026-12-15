using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Domain.Invoices;

/// <summary>
/// An invoice (INV-01..14). Amounts are snapshots of the C# calculation (AI-05);
/// seller and buyer fields are copied when the invoice becomes Sent (INV-06).
/// Business rules are added in Phase 4.
/// </summary>
public class Invoice : IUserOwned
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public int ClientId { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    public InvoiceSource Source { get; set; }

    public int? AiSessionId { get; set; }

    /// <summary>INV-YYYY-NNNN; null while Draft (INV-03).</summary>
    public string? InvoiceNumber { get; set; }

    public short? NumberYear { get; set; }

    public int? NumberSequence { get; set; }

    /// <summary>User's local calendar date.</summary>
    public DateOnly IssueDate { get; set; }

    /// <summary>User's local calendar date.</summary>
    public DateOnly DueDate { get; set; }

    public string? PoNumber { get; set; }

    public string Currency { get; set; } = string.Empty;

    /// <summary>Invoice-level tax percentage (TAX-01).</summary>
    public decimal? TaxPercent { get; set; }

    /// <summary>Set only when the invoice uses an invoice-level discount (INV-10).</summary>
    public DiscountType? DiscountType { get; set; }

    public decimal? DiscountValue { get; set; }

    public decimal Subtotal { get; set; }

    public decimal DiscountTotal { get; set; }

    public decimal TaxTotal { get; set; }

    public decimal Total { get; set; }

    public string? Terms { get; set; }

    public string? Notes { get; set; }

    // Seller snapshot (filled when Sent).
    public string? SellerName { get; set; }
    public string? SellerAddress { get; set; }
    public string? SellerEmail { get; set; }
    public string? SellerPhone { get; set; }
    public string? SellerTaxNumber { get; set; }
    public string? SellerBankDetails { get; set; }

    // Buyer snapshot (filled when Sent).
    public string? BuyerName { get; set; }
    public string? BuyerEmail { get; set; }
    public string? BuyerAddress { get; set; }
    public string? BuyerTaxId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? SentAt { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? PaidAt { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? CancelledAt { get; set; }

    /// <summary>Soft delete; Drafts only (INV-13).</summary>
    public bool IsDeleted { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = [];

    public List<InvoiceLineItem> LineItems { get; set; } = [];
}
