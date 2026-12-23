using PromptToInvoice.Domain.Clients;

namespace PromptToInvoice.Application.Clients;

public enum SaveClientResult
{
    Saved,
    NotFound,
    DuplicateName, // CLI-06
}

public enum DeleteClientResult
{
    Deleted,
    NotFound,
    HasInvoices, // CLI-05
}

/// <summary>The signed-in user's clients (CLI-01..06).</summary>
public interface IClientService
{
    /// <summary>All clients, by name.</summary>
    Task<IReadOnlyList<Client>> ListAsync(CancellationToken cancellationToken = default);

    Task<Client?> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Adds a client when <paramref name="id"/> is null, otherwise changes that client.</summary>
    Task<(SaveClientResult Result, int Id)> SaveAsync(int? id, Action<Client> apply, CancellationToken cancellationToken = default);

    Task<DeleteClientResult> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
