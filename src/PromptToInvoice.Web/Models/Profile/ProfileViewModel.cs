using System.ComponentModel.DataAnnotations;
using PromptToInvoice.Domain.Profiles;
using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Web.Models.Profile;

/// <summary>The business profile form (PROF-02). The initial values are the owner's defaults for a new profile (PROF-07).</summary>
public sealed class ProfileViewModel
{
    [Required, StringLength(200), Display(Name = "Business name")]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Address { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(50)]
    public string? Phone { get; set; }

    [StringLength(50), Display(Name = "Tax / VAT number")]
    public string? TaxNumber { get; set; }

    [StringLength(1000), Display(Name = "Bank details")]
    public string? BankDetails { get; set; }

    [Required, Display(Name = "Default currency")]
    public string DefaultCurrency { get; set; } = "USD";

    [Required, Range(0, 365), Display(Name = "Payment terms (days)")]
    public int? DefaultPaymentTermsDays { get; set; } = 30;

    [StringLength(1000), Display(Name = "Payment terms text")]
    public string? DefaultTermsText { get; set; }

    /// <summary>Empty for a new profile; the page then selects the browser's timezone.</summary>
    [Required, StringLength(64), Display(Name = "Timezone")]
    public string TimeZoneId { get; set; } = string.Empty;

    [EnumDataType(typeof(PageSize)), Display(Name = "PDF page size")]
    public PageSize PageSize { get; set; } = PageSize.A4;

    [EnumDataType(typeof(DateFormat)), Display(Name = "Date format")]
    public DateFormat DateFormat { get; set; } = DateFormat.Iso;

    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Choose a color such as #1F4E79."), Display(Name = "Brand color")]
    public string AccentColor { get; set; } = "#1F4E79";

    [Display(Name = "Logo")]
    public IFormFile? LogoFile { get; set; }

    [Display(Name = "Remove the current logo")]
    public bool RemoveLogo { get; set; }

    public static ProfileViewModel From(BusinessProfile p) => new()
    {
        Name = p.Name,
        Address = p.Address,
        Email = p.Email,
        Phone = p.Phone,
        TaxNumber = p.TaxNumber,
        BankDetails = p.BankDetails,
        DefaultCurrency = p.DefaultCurrency,
        DefaultPaymentTermsDays = p.DefaultPaymentTermsDays,
        DefaultTermsText = p.DefaultTermsText,
        TimeZoneId = p.TimeZoneId,
        PageSize = p.PageSize,
        DateFormat = p.DateFormat,
        AccentColor = p.AccentColor,
    };

    /// <summary>Copies everything except the logo.</summary>
    public void ApplyTo(BusinessProfile p)
    {
        p.Name = Name.Trim();
        p.Address = Address.Trim();
        p.Email = Email.Trim();
        p.Phone = Phone?.Trim();
        p.TaxNumber = TaxNumber?.Trim();
        p.BankDetails = BankDetails?.Trim();
        p.DefaultCurrency = DefaultCurrency;
        p.DefaultPaymentTermsDays = DefaultPaymentTermsDays!.Value;
        p.DefaultTermsText = DefaultTermsText?.Trim();
        p.TimeZoneId = TimeZoneId;
        p.PageSize = PageSize;
        p.DateFormat = DateFormat;
        p.AccentColor = AccentColor.ToUpperInvariant();
    }
}
