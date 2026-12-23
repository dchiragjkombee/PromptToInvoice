using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Application.Profiles;
using PromptToInvoice.Domain.Profiles;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Infrastructure.Profiles;

/// <summary>The tenant filter in AppDbContext limits every query to the signed-in user (AUTH-05).</summary>
public sealed class ProfileService(AppDbContext db, TimeProvider clock) : IProfileService
{
    public Task<bool> ExistsAsync(CancellationToken cancellationToken = default) =>
        db.BusinessProfiles.AnyAsync(cancellationToken);

    public Task<BusinessProfile?> GetAsync(CancellationToken cancellationToken = default) =>
        db.BusinessProfiles.AsNoTracking().SingleOrDefaultAsync(cancellationToken);

    public async Task<Logo?> GetLogoAsync(CancellationToken cancellationToken = default)
    {
        var logo = await db.BusinessProfiles
            .Where(p => p.Logo != null)
            .Select(p => new { p.Logo, p.LogoContentType })
            .SingleOrDefaultAsync(cancellationToken);
        return logo is null ? null : new Logo(logo.Logo!, logo.LogoContentType!);
    }

    public async Task SaveAsync(Action<BusinessProfile> apply, CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveOnceAsync(apply, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicate())
        {
            // The form was sent twice at the same moment: the other request created the profile, so change that one.
            db.ChangeTracker.Clear();
            await SaveOnceAsync(apply, cancellationToken);
        }
    }

    private async Task SaveOnceAsync(Action<BusinessProfile> apply, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var profile = await db.BusinessProfiles.SingleOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            profile = new BusinessProfile { CreatedAt = now };
            db.BusinessProfiles.Add(profile);
        }

        apply(profile);
        profile.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
    }
}
