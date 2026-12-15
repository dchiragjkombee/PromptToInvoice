using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Domain.Invoices;

/// <summary>Last invoice number given out per user and issue-date year (INV-02, INV-03).</summary>
public class InvoiceNumberSequence : IUserOwned
{
    public string UserId { get; set; } = string.Empty;

    public short Year { get; set; }

    public int LastNumber { get; set; }
}
