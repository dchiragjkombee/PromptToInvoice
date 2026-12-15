namespace PromptToInvoice.Domain.Shared;

/// <summary>
/// An entity that belongs to one user (tenant). The database only ever returns the
/// current user's rows for these entities (AUTH-05).
/// </summary>
public interface IUserOwned
{
    string UserId { get; set; }
}
