using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PromptToInvoice.Application.Abstractions;

namespace PromptToInvoice.Infrastructure.Email;

/// <summary>In-memory email queue and the background service that empties it, one email at a time.</summary>
public sealed class EmailQueue(IEmailSender sender, ILogger<EmailQueue> logger) : BackgroundService, IEmailQueue
{
    /// <summary>Keeps a stuck mail server from filling the memory.</summary>
    private const int Capacity = 1000;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(Capacity);

    public void Enqueue(EmailMessage message)
    {
        if (!_channel.Writer.TryWrite(message))
        {
            logger.LogError("Email '{Subject}' dropped: the queue is full", message.Subject);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _channel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await sender.SendAsync(message, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // One failed email must not stop the ones after it.
                logger.LogError(ex, "Sending email '{Subject}' failed", message.Subject);
            }
        }
    }
}
