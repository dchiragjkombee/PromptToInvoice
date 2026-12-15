namespace PromptToInvoice.Web.Infrastructure;

/// <summary>Settings of the web app (configuration section "App").</summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>
    /// The site's public address, e.g. "https://localhost:7260". Links in emails start with it,
    /// never with the request's Host header, which the sender of the request controls.
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>NFR-01: HTTPS only.</summary>
    public bool IsValid => Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
