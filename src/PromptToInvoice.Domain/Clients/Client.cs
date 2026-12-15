using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Domain.Clients;

/// <summary>A customer the user bills (CLI-01..05).</summary>
public class Client : IUserOwned
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Email { get; set; }

    /// <summary>One multi-line text field.</summary>
    public string? Address { get; set; }

    public string? TaxId { get; set; }

    /// <summary>Optional ISO 4217 code used before the profile default (CUR-03).</summary>
    public string? Currency { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC.</summary>
    public DateTime UpdatedAt { get; set; }
}
