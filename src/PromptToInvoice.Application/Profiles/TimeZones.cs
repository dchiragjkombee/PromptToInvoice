namespace PromptToInvoice.Application.Profiles;

/// <summary>IANA timezones, e.g. "Europe/Berlin", on Windows and Linux.</summary>
public static class TimeZones
{
    /// <summary>One IANA id per timezone the computer knows, for a drop-down list.</summary>
    public static IReadOnlyList<string> Ids { get; } =
    [
        .. TimeZoneInfo.GetSystemTimeZones()
            .Select(z => z.HasIanaId ? z.Id : TimeZoneInfo.TryConvertWindowsIdToIanaId(z.Id, out var iana) ? iana : null)
            .OfType<string>()
            .Where(IsValid)
            .Distinct()
            .Order(StringComparer.Ordinal),
    ];

    public static bool IsValid(string? id) =>
        !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) && zone.HasIanaId;
}
