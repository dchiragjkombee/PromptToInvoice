using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Infrastructure.Persistence;

public sealed class CurrencyService(AppDbContext db) : ICurrencyService
{
    public async Task<IReadOnlyList<Currency>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Currencies.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Code).ToListAsync(cancellationToken);
}
