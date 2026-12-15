using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Domain.Invoices;

/// <summary>One line of an invoice. Amount is stored unrounded (TAX-04).</summary>
public class InvoiceLineItem : IUserOwned
{
    public int Id { get; set; }

    /// <summary>Same as the invoice's.</summary>
    public string UserId { get; set; } = string.Empty;

    public int InvoiceId { get; set; }

    public int SortOrder { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal Rate { get; set; }

    /// <summary>Only when the invoice has no invoice-level discount (INV-10).</summary>
    public DiscountType? DiscountType { get; set; }

    public decimal? DiscountValue { get; set; }

    /// <summary>Null = use the invoice's TaxPercent.</summary>
    public decimal? TaxPercent { get; set; }

    public decimal Amount { get; set; }
}
