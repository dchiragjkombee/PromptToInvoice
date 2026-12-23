using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Domain.Profiles;
using PromptToInvoice.Domain.Shared;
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

    /// <summary>Adds an account, with a business profile so that every page opens (PROF-06), and returns its email.</summary>
    public async Task<string> CreateAccountAsync(bool confirmed = true, bool profile = true)
    {
        var email = NewEmail();
        await WithUsersAsync(async users =>
        {
            var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = confirmed };
            var result = await users.CreateAsync(user, Password);
            Assert.True(result.Succeeded);
            if (profile)
            {
                await WithDbAsync(async db =>
                {
                    db.BusinessProfiles.Add(new BusinessProfile
                    {
                        UserId = user.Id, Name = "Test Studio", Address = "1 Test Street", Email = "studio@example.test",
                        DefaultCurrency = "USD", DefaultPaymentTermsDays = 30, TimeZoneId = "Europe/Berlin",
                        PageSize = PageSize.A4, DateFormat = DateFormat.Iso, AccentColor = "#000000",
                        CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
                    });
                    return await db.SaveChangesAsync();
                });
            }
            return true;
        });
        return email;
    }

    /// <summary>Runs on the database with no signed-in user.</summary>
    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>A browser logged in as a new user.</summary>
    public async Task<Browser> LogInAsync(bool profile = true)
    {
        var email = await CreateAccountAsync(profile: profile);
        var browser = new Browser(CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false }), email);
        var response = await browser.PostAsync("/Account/Login", new() { ["Email"] = email, ["Password"] = Password });
        Assert.Equal(HttpStatusCode.Redirect, response.Status);
        return browser;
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

public sealed record Reply(HttpStatusCode Status, string? Location, string Text);

/// <summary>Opens pages and submits their forms, with the anti-forgery token.</summary>
public sealed partial class Browser(HttpClient http, string email)
{
    public string Email => email;

    public HttpClient Http => http;

    public async Task<Reply> GetAsync(string url)
    {
        using var response = await http.GetAsync(url);
        return await ReadAsync(response);
    }

    /// <summary>Submits a form. The token comes from <paramref name="formUrl"/>, or from the page itself.</summary>
    public async Task<Reply> PostAsync(string url, Dictionary<string, string> form, byte[]? logo = null, string? formUrl = null)
    {
        var page = await http.GetStringAsync(formUrl ?? url);
        using var content = new MultipartFormDataContent
        {
            { new StringContent(TokenPattern().Match(page).Groups[1].Value), "__RequestVerificationToken" },
        };
        foreach (var (name, value) in form)
        {
            content.Add(new StringContent(value), name);
        }
        if (logo is not null)
        {
            content.Add(new ByteArrayContent(logo), "LogoFile", "logo.png");
        }

        using var response = await http.PostAsync(url, content);
        return await ReadAsync(response);
    }

    private static async Task<Reply> ReadAsync(HttpResponseMessage response) =>
        new(response.StatusCode, response.Headers.Location?.OriginalString,
            WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();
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

/// <summary>All page tests share one running app: Serilog's start-up logger can be used only once per process.</summary>
[CollectionDefinition(Name)]
public sealed class WebAppCollection : ICollectionFixture<WebAppFixture>
{
    public const string Name = "WebApp";
}
