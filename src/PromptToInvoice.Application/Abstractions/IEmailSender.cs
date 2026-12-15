namespace PromptToInvoice.Application.Abstractions;

/// <summary>A file attached to an email (used for invoice PDFs in Phase 5).</summary>
public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>An email to send.</summary>
public sealed record EmailMessage(
    string ToAddress,
    string Subject,
    string HtmlBody,
    IReadOnlyList<EmailAttachment>? Attachments = null);

/// <summary>Sends email through the configured SMTP server.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
