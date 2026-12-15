using PromptToInvoice.Domain.Shared;

namespace PromptToInvoice.Domain.Ai;

public enum AiSessionStatus : byte
{
    Open = 1,
    DraftCreated = 2,
    Abandoned = 3,
    Failed = 4,
}

public enum AiMessageRole : byte
{
    User = 1,
    Assistant = 2,
}

/// <summary>One prompt-to-draft conversation, kept permanently (AI-12).</summary>
public class AiSession : IUserOwned
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public AiSessionStatus Status { get; set; } = AiSessionStatus.Open;

    /// <summary>The model id used, e.g. the Claude model.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime StartedAt { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? EndedAt { get; set; }

    public List<AiMessage> Messages { get; set; } = [];
}

/// <summary>A prompt, follow-up question, answer or extracted JSON (AI-12).</summary>
public class AiMessage : IUserOwned
{
    public long Id { get; set; }

    /// <summary>Same as the session's.</summary>
    public string UserId { get; set; } = string.Empty;

    public int AiSessionId { get; set; }

    public AiMessageRole Role { get; set; }

    public string Content { get; set; } = string.Empty;

    public int? InputTokens { get; set; }

    public int? OutputTokens { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>AI requests per user per local day (AI-07, AI-08, AI-11).</summary>
public class AiUsage : IUserOwned
{
    public string UserId { get; set; } = string.Empty;

    /// <summary>The user's local date.</summary>
    public DateOnly UsageDate { get; set; }

    public int RequestCount { get; set; }
}
