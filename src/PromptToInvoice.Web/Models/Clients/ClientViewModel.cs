using System.ComponentModel.DataAnnotations;
using PromptToInvoice.Domain.Clients;

namespace PromptToInvoice.Web.Models.Clients;

/// <summary>The client form (CLI-02).</summary>
public sealed class ClientViewModel
{
    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [EmailAddress, StringLength(256)]
    public string? Email { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [StringLength(50), Display(Name = "Tax ID")]
    public string? TaxId { get; set; }

    /// <summary>Optional: without it the profile's currency is used (CUR-03).</summary>
    public string? Currency { get; set; }

    public static ClientViewModel From(Client c) => new()
    {
        Name = c.Name,
        Email = c.Email,
        Address = c.Address,
        TaxId = c.TaxId,
        Currency = c.Currency,
    };

    public void ApplyTo(Client c)
    {
        c.Name = Name.Trim();
        c.Email = Email?.Trim();
        c.Address = Address?.Trim();
        c.TaxId = TaxId?.Trim();
        c.Currency = Currency;
    }
}
