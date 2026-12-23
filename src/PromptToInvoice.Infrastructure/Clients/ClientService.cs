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

        // Asked first, because a refused save writes the user's id and the client's name to the log.
        if (await db.Clients.AnyAsync(c => c.Id != client.Id && c.Name == client.Name, cancellationToken))
        {
            db.ChangeTracker.Clear();
            return (SaveClientResult.DuplicateName, 0);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request deleted the client after it was loaded here.
            db.ChangeTracker.Clear();
            return (SaveClientResult.NotFound, 0);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicate())
        {
            // Two requests at the same moment can both pass the check above. The unique index stops the second (CLI-06).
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
        catch (DbUpdateConcurrencyException)
        {
            // Another request, such as a second click, deleted the client after it was loaded here.
            db.ChangeTracker.Clear();
            return DeleteClientResult.NotFound;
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
