using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Application.Abstractions;

/// <summary>The currencies a user can choose (CUR-01).</summary>
public interface ICurrencyService
{
    Task<IReadOnlyList<Currency>> ListAsync(CancellationToken cancellationToken = default);
}
