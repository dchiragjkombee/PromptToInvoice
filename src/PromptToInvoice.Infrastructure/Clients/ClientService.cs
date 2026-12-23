using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Application.Clients;
using PromptToInvoice.Domain.Clients;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Infrastructure.Clients;

/// <summary>The tenant filter in AppDbContext limits every query to the signed-in user (AUTH-05).</summary>
public sealed class ClientService(AppDbContext db, TimeProvider clock) : IClientService
{
    public async Task<IReadOnlyList<Client>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Clients.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);

    public Task<Client?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<(SaveClientResult Result, int Id)> SaveAsync(
        int? id, Action<Client> apply, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        Client? client;
        if (id is null)
        {
            client = new Client { CreatedAt = now };
            db.Clients.Add(client);
        }
        else
        {
            client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (client is null)
            {
                return (SaveClientResult.NotFound, 0);
            }
        }

        apply(client);
        client.UpdatedAt = now;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicate())
        {
            // The unique index decides, so two requests at the same moment cannot both add the name (CLI-06).
            db.ChangeTracker.Clear();
            return (SaveClientResult.DuplicateName, 0);
        }
        return (SaveClientResult.Saved, client.Id);
    }

    public async Task<DeleteClientResult> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (client is null)
        {
            return DeleteClientResult.NotFound;
        }

        db.Clients.Remove(client);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsForeignKey())
        {
            // The foreign key from Invoices refuses it (CLI-05). A deleted Draft keeps its row, so it counts too.
            db.ChangeTracker.Clear();
            return DeleteClientResult.HasInvoices;
        }
        return DeleteClientResult.Deleted;
    }
}
