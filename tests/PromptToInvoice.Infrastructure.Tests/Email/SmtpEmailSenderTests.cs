using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Infrastructure.Email;

namespace PromptToInvoice.Infrastructure.Tests.Email;

public sealed class SmtpEmailSenderTests
{
    [Fact]
    public async Task Nothing_secret_is_sent_when_the_server_does_not_offer_encryption()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = RunPlainTextServerAsync(listener);
        var sender = new SmtpEmailSender(Options.Create(new SmtpOptions
        {
            Host = "127.0.0.1", Port = ((IPEndPoint)listener.LocalEndpoint).Port,
            FromAddress = "from@example.test", Username = "user", Password = "not-a-real-password",
        }), NullLogger<SmtpEmailSender>.Instance);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            sender.SendAsync(new EmailMessage("to@example.test", "Subject", "<p>Body</p>")));

        var received = await server.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains(received, line => line.StartsWith("EHLO", StringComparison.Ordinal));
        Assert.DoesNotContain(received, line => line.StartsWith("AUTH", StringComparison.Ordinal));
        Assert.DoesNotContain(received, line => line.StartsWith("MAIL", StringComparison.Ordinal));
    }

    /// <summary>A mail server without STARTTLS that refuses every login. Returns the commands it received.</summary>
    private static async Task<List<string>> RunPlainTextServerAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync();
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        var received = new List<string>();
        try
        {
            await writer.WriteLineAsync("220 test");
            while (await reader.ReadLineAsync() is { } line)
            {
                received.Add(line);
                await writer.WriteLineAsync(line.StartsWith("EHLO", StringComparison.Ordinal)
                    ? "250-test\r\n250 AUTH PLAIN"
                    : "535 refused");
            }
        }
        catch (IOException)
        {
            // The client closed the connection.
        }
        return received;
    }
}
