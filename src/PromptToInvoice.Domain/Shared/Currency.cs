namespace PromptToInvoice.Domain.Shared;

/// <summary>ISO 4217 currency reference data (CUR-01, CUR-04).</summary>
public class Currency
{
    /// <summary>ISO 4217 code, e.g. "USD".</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Number of decimal places, e.g. 2 for USD, 0 for JPY, 3 for BHD.</summary>
    public byte MinorUnits { get; set; }

    public bool IsActive { get; set; } = true;
}
