using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Domain.Profiles;

/// <summary>The seller's business details (PROF-01..05). One per user in the MVP.</summary>
public class BusinessProfile : IUserOwned
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>One multi-line text field.</summary>
    public string Address { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? TaxNumber { get; set; }

    public string? BankDetails { get; set; }

    public string DefaultCurrency { get; set; } = string.Empty;

    /// <summary>Due date = issue date + this many days.</summary>
    public int DefaultPaymentTermsDays { get; set; }

    public string? DefaultTermsText { get; set; }

    /// <summary>IANA timezone id, e.g. "Europe/Berlin".</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    public PageSize PageSize { get; set; }

    public DateFormat DateFormat { get; set; }

    /// <summary>Hex color, e.g. "#1F4E79" (TPL-02).</summary>
    public string AccentColor { get; set; } = string.Empty;

    /// <summary>PNG, JPG or SVG, max 1 MB (PROF-05).</summary>
    public byte[]? Logo { get; set; }

    public string? LogoContentType { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC.</summary>
    public DateTime UpdatedAt { get; set; }
}
