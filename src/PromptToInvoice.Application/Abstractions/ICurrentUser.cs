namespace PromptToInvoice.Application.Abstractions;

/// <summary>The signed-in user for the current request, or none.</summary>
public interface ICurrentUser
{
    /// <summary>The Identity user id, or null when nobody is signed in.</summary>
    string? UserId { get; }
}
