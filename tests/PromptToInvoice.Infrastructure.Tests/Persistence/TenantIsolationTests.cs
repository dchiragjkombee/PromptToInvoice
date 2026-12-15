using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Domain.Ai;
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

    [Fact]
    public async Task Another_users_row_cannot_be_updated_or_deleted_through_a_detached_object()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        var bobClientId = await AddClientAsync(bob, "Bob Client");
        var now = DateTime.UtcNow;

        // Claims to be Alice's row, but the id is Bob's.
        Client Forged() => new() { Id = bobClientId, UserId = alice, Name = "Stolen", CreatedAt = now, UpdatedAt = now };
        await using (var update = db.CreateContext(alice))
        {
            update.Clients.Update(Forged());
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => update.SaveChangesAsync());
        }
        await using (var delete = db.CreateContext(alice))
        {
            delete.Clients.Remove(Forged());
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => delete.SaveChangesAsync());
        }

        await using var asBob = db.CreateContext(bob);
        Assert.Equal("Bob Client", (await asBob.Clients.SingleAsync()).Name);
    }

    [Fact]
    public async Task Line_items_and_AI_messages_are_filtered_by_user()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        var invoiceId = await AddInvoiceAsync(bob, await AddClientAsync(bob, "B"), deleted: false);
        await using (var asBob = db.CreateContext(bob))
        {
            // UserId is left out on purpose: it is filled in for children too.
            var invoice = await asBob.Invoices.SingleAsync(i => i.Id == invoiceId);
            invoice.LineItems.Add(new InvoiceLineItem { Description = "Work", Quantity = 1, Rate = 10, Amount = 10 });
            asBob.AiSessions.Add(new AiSession
            {
                Model = "test", StartedAt = DateTime.UtcNow,
                Messages = [new AiMessage { Role = AiMessageRole.User, Content = "secret", CreatedAt = DateTime.UtcNow }],
            });
            await asBob.SaveChangesAsync();
            Assert.Equal(1, await asBob.InvoiceLineItems.CountAsync());
            Assert.Equal(1, await asBob.AiMessages.CountAsync());
        }

        await using var asAlice = db.CreateContext(alice);

        Assert.Equal(0, await asAlice.InvoiceLineItems.CountAsync());
        Assert.Equal(0, await asAlice.AiMessages.CountAsync());
    }

    [Fact]
    public async Task A_line_item_cannot_be_added_to_another_users_invoice()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        var bobInvoiceId = await AddInvoiceAsync(bob, await AddClientAsync(bob, "B"), deleted: false);

        await using var asAlice = db.CreateContext(alice);
        asAlice.InvoiceLineItems.Add(new InvoiceLineItem { InvoiceId = bobInvoiceId, Description = "Sneaky" });

        await Assert.ThrowsAsync<DbUpdateException>(() => asAlice.SaveChangesAsync());
    }

    [Fact]
    public async Task An_invoice_cannot_use_another_users_client()
    {
        var alice = await db.CreateUserAsync();
        var bob = await db.CreateUserAsync();
        var bobClientId = await AddClientAsync(bob, "Bob Client");

        await Assert.ThrowsAsync<DbUpdateException>(() => AddInvoiceAsync(alice, bobClientId, deleted: false));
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

    private async Task<int> AddInvoiceAsync(string userId, int clientId, bool deleted)
    {
        await using var context = db.CreateContext(userId);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var invoice = new Invoice
        {
            UserId = userId, ClientId = clientId, Status = InvoiceStatus.Draft, Source = InvoiceSource.Manual,
            IssueDate = today, DueDate = today, Currency = "USD", IsDeleted = deleted, CreatedAt = now, UpdatedAt = now,
        };
        context.Invoices.Add(invoice);
        await context.SaveChangesAsync();
        return invoice.Id;
    }
}
