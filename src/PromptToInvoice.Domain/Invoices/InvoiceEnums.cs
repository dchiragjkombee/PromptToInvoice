namespace PromptToInvoice.Domain.Invoices;

/// <summary>Invoice lifecycle (INV-04).</summary>
public enum InvoiceStatus : byte
{
    Draft = 1,
    Sent = 2,
    Paid = 3,
    Overdue = 4,
    Cancelled = 5,
}

/// <summary>How the invoice was created (INV-12).</summary>
public enum InvoiceSource : byte
{
    Ai = 1,
    Manual = 2,
}
