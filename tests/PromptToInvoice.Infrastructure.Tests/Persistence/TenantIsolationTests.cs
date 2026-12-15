using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Domain.Clients;
using PromptToInvoice.Domain.Invoices;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Infrastructure.Tests.Persistence;

/// <summary>AUTH-05: a user can never see or change another user's data.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class TenantIsolationTests(DatabaseFixture db)
{
    [Fact]
    public async Task User_sees_only_own_clients()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        await AddClientAsync(alice, "Alice Client");
        await AddClientAsync(bob, "Bob Client");

        await using var asAlice = db.CreateContext(alice);
        var names = await asAlice.Clients.Select(c => c.Name).ToListAsync();

        Assert.Equal(["Alice Client"], names);
    }

    [Fact]
    public async Task Another_users_row_cannot_be_found_by_id()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        var bobClientId = await AddClientAsync(bob, "Bob Client");

        await using var asAlice = db.CreateContext(alice);

        Assert.Null(await asAlice.Clients.FindAsync(bobClientId));
    }

    [Fact]
    public async Task With_no_signed_in_user_nothing_is_returned()
    {
        var alice = await db.CreateUserAsync();
        await AddClientAsync(alice, "Alice Client");

        await using var anonymous = db.CreateContext();

        Assert.False(await anonymous.Clients.AnyAsync());
    }

    [Fact]
    public async Task New_rows_get_the_signed_in_users_id()
    {
        var alice = await db.CreateUserAsync();

        await using (var asAlice = db.CreateContext(alice))
        {
            var now = DateTime.UtcNow;
            asAlice.Clients.Add(new Client { Name = "No UserId set", CreatedAt = now, UpdatedAt = now });
            await asAlice.SaveChangesAsync();
        }

        await using var check = db.CreateContext(alice);
        Assert.Contains(await check.Clients.ToListAsync(), c => c.Name == "No UserId set" && c.UserId == alice);
    }

    [Fact]
    public async Task Saving_a_row_for_another_user_is_refused()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();

        await using var asAlice = db.CreateContext(alice);
        var now = DateTime.UtcNow;
        asAlice.Clients.Add(new Client { UserId = bob, Name = "Sneaky", CreatedAt = now, UpdatedAt = now });

        await Assert.ThrowsAsync<InvalidOperationException>(() => asAlice.SaveChangesAsync());
    }

    [Fact]
    public async Task Invoices_are_filtered_by_user_and_soft_delete()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        var aliceClient = await AddClientAsync(alice, "A");
        var bobClient = await AddClientAsync(bob, "B");
        await AddInvoiceAsync(alice, aliceClient, deleted: false);
        await AddInvoiceAsync(alice, aliceClient, deleted: true);
        await AddInvoiceAsync(bob, bobClient, deleted: false);

        await using var asAlice = db.CreateContext(alice);

        Assert.Equal(1, await asAlice.Invoices.CountAsync());
        // Turning off only the soft-delete filter still keeps the tenant filter.
        Assert.Equal(2, await asAlice.Invoices.IgnoreQueryFilters([QueryFilters.SoftDelete]).CountAsync());
    }

    private async Task<int> AddClientAsync(string userId, string name)
    {
        await using var context = db.CreateContext(userId);
        var now = DateTime.UtcNow;
        var client = new Client { UserId = userId, Name = name, CreatedAt = now, UpdatedAt = now };
        context.Clients.Add(client);
        await context.SaveChangesAsync();
        return client.Id;
    }

    private async Task AddInvoiceAsync(string userId, int clientId, bool deleted)
    {
        await using var context = db.CreateContext(userId);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        context.Invoices.Add(new Invoice
        {
            UserId = userId, ClientId = clientId, Status = InvoiceStatus.Draft, Source = InvoiceSource.Manual,
            IssueDate = today, DueDate = today, Currency = "USD", IsDeleted = deleted, CreatedAt = now, UpdatedAt = now,
        });
        await context.SaveChangesAsync();
    }
}
