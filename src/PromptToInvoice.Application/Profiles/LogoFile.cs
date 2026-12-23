using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace PromptToInvoice.Application.Profiles;

/// <summary>
/// Checks an uploaded logo (PROF-05). The type is read from the content, never from the file name or the browser.
/// </summary>
public static partial class LogoFile
{
    public const int MaxBytes = 1024 * 1024;

    public const string TooLarge = "The logo can be at most 1 MB.";
    public const string WrongType = "The logo must be a PNG, JPG or SVG file.";
    public const string UnsafeSvg =
        "This SVG contains scripts or links to other files. Export it again as a plain SVG, or use a PNG.";

    /// <summary>Returns the logo, or the message to show when it cannot be used.</summary>
    public static (Logo? Logo, string? Error) Check(byte[] content)
    {
        if (content.Length > MaxBytes)
        {
            return (null, TooLarge);
        }

        ReadOnlySpan<byte> start = content;
        if (start.StartsWith<byte>([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return (new Logo(content, "image/png"), null);
        }
        if (start.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
        {
            return (new Logo(content, "image/jpeg"), null);
        }
        return CheckSvg(content);
    }

    private static (Logo?, string?) CheckSvg(byte[] content)
    {
        // UTF-16 would hide text from the entity check below. SVG files are UTF-8 in practice.
        if (content.Contains((byte)0))
        {
            return (null, WrongType);
        }

        XDocument svg;
        try
        {
            // DTDs can declare entities that expand to a huge size or read other files, so they are never processed.
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            using var reader = XmlReader.Create(new MemoryStream(content), settings);
            svg = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return (null, WrongType);
        }

        if (svg.Root!.Name.LocalName != "svg" || svg.Root.Name.NamespaceName != "http://www.w3.org/2000/svg")
        {
            return (null, WrongType);
        }

        // An entity declaration was skipped above, but another program reading the file could still process it.
        var isSafe = !System.Text.Encoding.UTF8.GetString(content).Contains("<!ENTITY", StringComparison.OrdinalIgnoreCase)
                     && !svg.Nodes().OfType<XProcessingInstruction>().Any()
                     && svg.Descendants().All(IsSafe);
        return isSafe ? (new Logo(content, "image/svg+xml"), null) : (null, UnsafeSvg);
    }

    private static bool IsSafe(XElement element)
    {
        var name = element.Name.LocalName.ToLowerInvariant();
        if (name is "script" or "foreignobject" or "iframe" or "object" or "embed"
            || (name == "style" && !IsSafeCss(element.Value)))
        {
            return false;
        }

        return element.Attributes().Where(a => !a.IsNamespaceDeclaration).All(a =>
            !a.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase)
            && (a.Name.LocalName.ToLowerInvariant() is not ("href" or "src") || IsInternal(a.Value))
            && IsSafeCss(a.Value));
    }

    private static bool IsSafeCss(string css) =>
        !css.Contains("@import", StringComparison.OrdinalIgnoreCase)
        && UrlPattern().Matches(css).All(m => IsInternal(m.Groups[1].Value));

    /// <summary>A reference inside the same file, or an embedded picture.</summary>
    private static bool IsInternal(string reference)
    {
        var value = reference.Trim();
        return value.StartsWith('#')
               || value.StartsWith("data:image/png", StringComparison.OrdinalIgnoreCase)
               || value.StartsWith("data:image/jpeg", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"url\(\s*['""]?([^)]*)", RegexOptions.IgnoreCase)]
    private static partial Regex UrlPattern();
}
