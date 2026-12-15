namespace PromptToInvoice.Infrastructure.Email;

/// <summary>
/// SMTP settings (configuration section "Smtp"). No provider is hard-coded.
/// Username and Password are secrets: keep them in user-secrets / environment variables, never in appsettings.json.
/// </summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;

    /// <summary>Usually 587 (STARTTLS) or 465 (SSL).</summary>
    public int Port { get; set; } = 587;

    public string? Username { get; set; }

    public string? Password { get; set; }

    /// <summary>The address emails are sent from.</summary>
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "PromptToInvoice";
}
