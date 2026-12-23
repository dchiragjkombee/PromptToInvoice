using PromptToInvoice.Domain.Profiles;

namespace PromptToInvoice.Application.Profiles;

/// <summary>A stored logo (PROF-05).</summary>
public sealed record Logo(byte[] Content, string ContentType);

/// <summary>The signed-in user's business profile (PROF-01).</summary>
public interface IProfileService
{
    Task<bool> ExistsAsync(CancellationToken cancellationToken = default);

    Task<BusinessProfile?> GetAsync(CancellationToken cancellationToken = default);

    Task<Logo?> GetLogoAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates the profile, or changes the existing one. <paramref name="apply"/> may run twice.</summary>
    Task SaveAsync(Action<BusinessProfile> apply, CancellationToken cancellationToken = default);
}
