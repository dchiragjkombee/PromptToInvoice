namespace PromptToInvoice.Application.Abstractions;

/// <summary>
/// Sends email in the background, so a page's response time does not depend on the mail server.
/// The queue is in memory: emails still waiting when the app stops are lost. Use <see cref="IEmailSender"/>
/// when the caller must know that the email was sent.
/// </summary>
public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}
