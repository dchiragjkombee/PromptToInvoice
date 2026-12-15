using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Domain.Clients;
using PromptToInvoice.Infrastructure.Persistence;
using PromptToInvoice.Domain.Invoices;
using PromptToInvoice.Domain.Profiles;
using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Infrastructure.Tests.Persistence;

[Collection(DatabaseCollection.Name)]
public class StoredProcedureTests(DatabaseFixture db)
{
    [Fact]
    public async Task InvoiceNumber_Next_counts_per_user_and_year_without_gaps()
    {
        var userA = await db.CreateUserAsync();
        var userB = await db.CreateUserAsync();

        Assert.Equal(1, await NextAsync(userA, 2026));
        Assert.Equal(2, await NextAsync(userA, 2026));
        Assert.Equal(3, await NextAsync(userA, 2026));
        Assert.Equal(1, await NextAsync(userA, 2027)); // new year restarts
        Assert.Equal(1, await NextAsync(userB, 2026)); // separate sequence per user
    }

    [Fact]
    public async Task InvoiceNumber_Next_never_repeats_under_concurrency()
    {
        var user = await db.CreateUserAsync();

        var numbers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => NextAsync(user, 2026)));

        Assert.Equal(Enumerable.Range(1, 20), numbers.Order());
    }

    [Fact]
    public async Task InvoiceNumber_Next_refuses_to_run_outside_a_transaction()
    {
        var user = await db.CreateUserAsync();

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            db.ExecAsync("dbo.usp_InvoiceNumber_Next", ("@UserId", user), ("@Year", (short)2026)));

        Assert.Contains("transaction", error.Message);
    }

    [Fact]
    public async Task Invoice_search_never_shows_another_users_client_name()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        var aliceClient = await SeedProfileAndClientAsync(alice, "Europe/Berlin");
        var bobClient = await SeedProfileAndClientAsync(bob, "Europe/Berlin");
        var day = new DateOnly(2026, 12, 1);
        var invoiceId = await AddInvoiceAsync(alice, aliceClient, InvoiceStatus.Draft, "EUR", 10m, day, day);

        // The foreign key refuses such a row, so switch it off inside a transaction that is rolled back.
        await using var connection = new SqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = new SqlCommand("""
            ALTER TABLE dbo.Invoices NOCHECK CONSTRAINT ALL;
            UPDATE dbo.Invoices SET ClientId = @BobClient WHERE Id = @InvoiceId;
            EXEC dbo.usp_Invoice_Search @UserId = @Alice;
            """, connection, transaction);
        command.Parameters.AddWithValue("@BobClient", bobClient);
        command.Parameters.AddWithValue("@InvoiceId", invoiceId);
        command.Parameters.AddWithValue("@Alice", alice);
        await using var reader = await command.ExecuteReaderAsync();

        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task MarkOverdue_only_changes_Sent_invoices_past_due_in_that_timezone()
    {
        var user = await db.CreateUserAsync();
        var clientId = await SeedProfileAndClientAsync(user, "Europe/Berlin");
        var today = new DateOnly(2026, 12, 14);

        var pastDue = await AddInvoiceAsync(user, clientId, InvoiceStatus.Sent, "EUR", 100m, today.AddDays(-30), today.AddDays(-1));
        var dueToday = await AddInvoiceAsync(user, clientId, InvoiceStatus.Sent, "EUR", 100m, today.AddDays(-30), today);
        var paid = await AddInvoiceAsync(user, clientId, InvoiceStatus.Paid, "EUR", 100m, today.AddDays(-30), today.AddDays(-1));
        var draft = await AddInvoiceAsync(user, clientId, InvoiceStatus.Draft, "EUR", 100m, today.AddDays(-30), today.AddDays(-1));

        // A different timezone must not touch this user's invoices.
        await db.ExecAsync("dbo.usp_Invoice_MarkOverdue", ("@TimeZoneId", "America/New_York"), ("@LocalToday", today.ToDateTime(TimeOnly.MinValue)));
        Assert.Equal(InvoiceStatus.Sent, await StatusAsync(pastDue));

        await db.ExecAsync("dbo.usp_Invoice_MarkOverdue", ("@TimeZoneId", "Europe/Berlin"), ("@LocalToday", today.ToDateTime(TimeOnly.MinValue)));

        Assert.Equal(InvoiceStatus.Overdue, await StatusAsync(pastDue));
        Assert.Equal(InvoiceStatus.Sent, await StatusAsync(dueToday));
        Assert.Equal(InvoiceStatus.Paid, await StatusAsync(paid));
        Assert.Equal(InvoiceStatus.Draft, await StatusAsync(draft));
    }

    [Fact]
    public async Task Dashboard_summary_returns_one_row_per_currency_and_skips_drafts_and_cancelled()
    {
        var user = await db.CreateUserAsync();
        var clientId = await SeedProfileAndClientAsync(user, "America/New_York");
        var today = new DateOnly(2026, 12, 14);

        await AddInvoiceAsync(user, clientId, InvoiceStatus.Sent, "USD", 100m, today, today.AddDays(30));      // unpaid
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Sent, "USD", 40m, today, today.AddDays(-1));       // unpaid, past due
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Paid, "USD", 200m, today, today);                  // paid
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Overdue, "USD", 50m, today, today.AddDays(-5));    // overdue
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Draft, "USD", 999m, today, today);                 // ignored
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Cancelled, "USD", 999m, today, today);             // ignored
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Sent, "EUR", 70m, today, today.AddDays(30));       // other currency

        var rows = await db.ExecAsync("dbo.usp_Dashboard_GetSummary", ("@UserId", user), ("@Today", today.ToDateTime(TimeOnly.MinValue)));

        Assert.Equal(["EUR", "USD"], rows.Select(r => (string)r["Currency"]!));
        var usd = rows.Single(r => (string)r["Currency"]! == "USD");
        Assert.Equal(390m, usd["Billed"]);
        Assert.Equal(200m, usd["Paid"]);
        Assert.Equal(190m, usd["Unpaid"]);
        Assert.Equal(90m, usd["Overdue"]);
        var eur = rows.Single(r => (string)r["Currency"]! == "EUR");
        Assert.Equal(70m, eur["Billed"]);
    }

    [Fact]
    public async Task Dashboard_monthly_returns_every_month_including_empty_ones()
    {
        var user = await db.CreateUserAsync();
        var clientId = await SeedProfileAndClientAsync(user, "America/New_York");

        await AddInvoiceAsync(user, clientId, InvoiceStatus.Paid, "USD", 100m, new DateOnly(2026, 9, 10), new DateOnly(2026, 10, 10));
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Sent, "USD", 30m, new DateOnly(2026, 11, 2), new DateOnly(2026, 12, 2));
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Paid, "EUR", 500m, new DateOnly(2026, 11, 5), new DateOnly(2026, 12, 5));

        var rows = await db.ExecAsync("dbo.usp_Dashboard_GetMonthly",
            ("@UserId", user), ("@Currency", "USD"),
            ("@FromMonth", new DateTime(2026, 9, 1)), ("@ToMonth", new DateTime(2026, 12, 31)));

        Assert.Equal(4, rows.Count);
        Assert.Equal([100m, 0m, 30m, 0m], rows.Select(r => (decimal)r["Billed"]!));
        Assert.Equal([100m, 0m, 0m, 0m], rows.Select(r => (decimal)r["Paid"]!));
    }

    [Fact]
    public async Task Invoice_search_filters_pages_and_hides_deleted_drafts()
    {
        var user = await db.CreateUserAsync();
        var clientId = await SeedProfileAndClientAsync(user, "America/New_York");
        var day = new DateOnly(2026, 12, 1);

        for (var i = 0; i < 5; i++)
        {
            await AddInvoiceAsync(user, clientId, InvoiceStatus.Sent, "USD", 10m, day.AddDays(i), day.AddDays(30), number: $"INV-2026-{i + 1:0000}");
        }
        await AddInvoiceAsync(user, clientId, InvoiceStatus.Draft, "USD", 10m, day, day, deleted: true);

        var page1 = await db.ExecAsync("dbo.usp_Invoice_Search", ("@UserId", user), ("@Page", 1), ("@PageSize", 2));
        Assert.Equal(2, page1.Count);
        Assert.Equal(5, page1[0]["TotalCount"]);
        Assert.Equal("INV-2026-0005", page1[0]["InvoiceNumber"]); // newest issue date first

        var byNumber = await db.ExecAsync("dbo.usp_Invoice_Search", ("@UserId", user), ("@InvoiceNumber", "0003"));
        Assert.Equal("INV-2026-0003", Assert.Single(byNumber)["InvoiceNumber"]);

        var drafts = await db.ExecAsync("dbo.usp_Invoice_Search", ("@UserId", user), ("@Status", (byte)InvoiceStatus.Draft));
        Assert.Empty(drafts);

        var otherUser = await db.CreateUserAsync();
        Assert.Empty(await db.ExecAsync("dbo.usp_Invoice_Search", ("@UserId", otherUser)));
    }

    /// <summary>Takes a number the way the app must: inside a transaction.</summary>
    private async Task<int> NextAsync(string userId, short year)
    {
        await using var connection = new SqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = new SqlCommand("EXEC dbo.usp_InvoiceNumber_Next @UserId, @Year", connection, transaction);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Year", year);
        var number = (int)(await command.ExecuteScalarAsync())!;
        await transaction.CommitAsync();
        return number;
    }

    private async Task<int> SeedProfileAndClientAsync(string userId, string timeZoneId)
    {
        await using var context = db.CreateContext();
        var now = DateTime.UtcNow;
        context.BusinessProfiles.Add(new BusinessProfile
        {
            UserId = userId, Name = "Test Studio", Address = "1 Test Street", Email = "studio@test.local",
            DefaultCurrency = "USD", DefaultPaymentTermsDays = 30, TimeZoneId = timeZoneId,
            PageSize = PageSize.A4, DateFormat = DateFormat.Iso, AccentColor = "#000000",
            CreatedAt = now, UpdatedAt = now,
        });
        var client = new Client { UserId = userId, Name = "Acme Corp", CreatedAt = now, UpdatedAt = now };
        context.Clients.Add(client);
        await context.SaveChangesAsync();
        return client.Id;
    }

    private async Task<int> AddInvoiceAsync(
        string userId, int clientId, InvoiceStatus status, string currency, decimal total,
        DateOnly issueDate, DateOnly dueDate, string? number = null, bool deleted = false)
    {
        await using var context = db.CreateContext();
        var now = DateTime.UtcNow;
        var invoice = new Invoice
        {
            UserId = userId, ClientId = clientId, Status = status, Source = InvoiceSource.Manual,
            InvoiceNumber = number, IssueDate = issueDate, DueDate = dueDate, Currency = currency,
            Subtotal = total, Total = total, IsDeleted = deleted, CreatedAt = now, UpdatedAt = now,
        };
        context.Invoices.Add(invoice);
        await context.SaveChangesAsync();
        return invoice.Id;
    }

    private async Task<InvoiceStatus> StatusAsync(int invoiceId)
    {
        await using var context = db.CreateContext();
        // No signed-in user here, so read past the tenant filter.
        return (await context.Invoices.IgnoreQueryFilters([QueryFilters.Tenant]).SingleAsync(x => x.Id == invoiceId)).Status;
    }
}
