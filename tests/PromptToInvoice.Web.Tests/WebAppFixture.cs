using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Web.Tests;

/// <summary>Runs the real web app in memory on its own LocalDB database. Emails are captured, never sent.</summary>
public sealed class WebAppFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Right#Pass1";

    private readonly string _database = $"PromptToInvoice_WebTest_{Guid.NewGuid():N}";

    public CapturingEmailSender Emails { get; } = new();

    public CountingPasswordHasher Hasher { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default",
            $"Server=(localdb)\\MSSQLLocalDB;Database={_database};Trusted_Connection=True;TrustServerCertificate=True");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Emails);
            services.AddSingleton<IPasswordHasher<IdentityUser>>(Hasher);
        });
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        EnsureTestDatabase(db);
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            EnsureTestDatabase(db);
            SqlConnection.ClearAllPools();
            await db.Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
    }

    /// <summary>Adds an account and returns its email.</summary>
    public async Task<string> CreateAccountAsync(bool confirmed = true)
    {
        var email = NewEmail();
        await WithUsersAsync(async users =>
        {
            var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = confirmed };
            var result = await users.CreateAsync(user, Password);
            Assert.True(result.Succeeded);
            return true;
        });
        return email;
    }

    public async Task<T> WithUsersAsync<T>(Func<UserManager<IdentityUser>, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>());
    }

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    /// <summary>Guards the development database: these tests may only touch their own one.</summary>
    private void EnsureTestDatabase(AppDbContext db) =>
        Assert.Equal(_database, db.Database.GetDbConnection().Database);
}

public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();
    private volatile TaskCompletionSource? _gate;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (_gate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }
        _sent.Enqueue(message);
    }

    /// <summary>Makes every send hang, like a slow mail server, until the result is disposed.</summary>
    public IDisposable Hang()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _gate = gate;
        return new Release(() => { _gate = null; gate.SetResult(); });
    }

    public IReadOnlyList<EmailMessage> SentTo(string email) => [.. _sent.Where(m => m.ToAddress == email)];

    /// <summary>Emails are sent in the background, so wait until the expected number has arrived.</summary>
    public async Task<IReadOnlyList<EmailMessage>> WaitForAsync(string email, int count = 1)
    {
        for (var i = 0; i < 100 && SentTo(email).Count < count; i++)
        {
            await Task.Delay(50);
        }
        var sent = SentTo(email);
        Assert.Equal(count, sent.Count);
        return sent;
    }

    private sealed class Release(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}

/// <summary>The real Identity hasher, counting the (slow) password checks.</summary>
public sealed class CountingPasswordHasher : PasswordHasher<IdentityUser>
{
    private int _checks;

    public int Checks => Volatile.Read(ref _checks);

    public override PasswordVerificationResult VerifyHashedPassword(IdentityUser user, string hashedPassword, string providedPassword)
    {
        Interlocked.Increment(ref _checks);
        return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}
