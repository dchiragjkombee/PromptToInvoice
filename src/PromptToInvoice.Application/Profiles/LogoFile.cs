using System.Text;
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
    private const long MaxPixels = 25_000_000;
    private const int MaxSvgDepth = 100;

    public const string TooLarge = "The logo can be at most 1 MB.";
    public const string WrongType = "The logo must be a PNG, JPG or SVG file.";
    public const string Damaged = "This picture is damaged or not complete. Save it again as a PNG or JPG.";
    public const string TooManyPixels = "This picture has too many pixels. Make it smaller, at most 25 megapixels (for example 5000 x 5000).";
    public const string UnsafeSvg =
        "This SVG contains parts a logo may not have, such as scripts, animation or links. Export it again as a plain SVG, or use a PNG.";

    /// <summary>Returns the logo, or the message to show when it cannot be used.</summary>
    public static (Logo? Logo, string? Error) Check(byte[] content)
    {
        if (content.Length > MaxBytes)
        {
            return (null, TooLarge);
        }

        if (PictureType(content) is not { } type)
        {
            return CheckSvg(content);
        }
        var error = CheckPictures([content]);
        return error is null ? (new Logo(content, type), null) : (null, error);
    }

    private static string? PictureType(ReadOnlySpan<byte> content) =>
        content.StartsWith<byte>([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png"
        : content.StartsWith<byte>([0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : null;

    /// <summary>Returns the problem with these pictures, or null. The pixel limit is for all of them together.</summary>
    private static string? CheckPictures(IEnumerable<byte[]?> pictures)
    {
        long pixels = 0;
        foreach (var picture in pictures)
        {
            var size = PictureType(picture) switch
            {
                "image/png" => PictureSize.OfPng(picture),
                "image/jpeg" => PictureSize.OfJpg(picture),
                _ => null,
            };
            if (size is not var (width, height))
            {
                return Damaged;
            }

            // Compared one by one, so the sum cannot overflow.
            pixels += (long)width * height;
            if (pixels > MaxPixels)
            {
                return TooManyPixels;
            }
        }
        return null;
    }

    private static (Logo?, string?) CheckSvg(byte[] content)
    {
        // UTF-16 would hide the DOCTYPE from the check below. SVG files are UTF-8 in practice.
        if (content.Contains((byte)0))
        {
            return (null, WrongType);
        }

        if (HasDeclarations(Encoding.UTF8.GetString(content)))
        {
            return (null, UnsafeSvg);
        }

        XDocument svg;
        try
        {
            // The DOCTYPE was checked above. It is skipped here, and the file that it names is never read.
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            if (IsTooDeep(content, settings))
            {
                return (null, UnsafeSvg);
            }
            using var reader = XmlReader.Create(new MemoryStream(content), settings);
            svg = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return (null, WrongType);
        }

        if (svg.Root!.Name.LocalName != "svg" || svg.Root.Name.NamespaceName != SvgRules.Svg)
        {
            return (null, WrongType);
        }

        if (!SvgRules.IsSafe(svg))
        {
            return (null, UnsafeSvg);
        }
        var error = CheckPictures(SvgRules.EmbeddedPictures(svg));
        return error is null ? (new Logo(content, "image/svg+xml"), null) : (null, error);
    }

    /// <summary>
    /// Declarations inside a DOCTYPE can add entities, and attributes such as onload that only the browser would see.
    /// Checked as text, because .NET can need minutes to read them. A DOCTYPE that only names the SVG standard is harmless.
    /// </summary>
    private static bool HasDeclarations(string svg) =>
        svg.Contains("<!DOCTYPE", StringComparison.Ordinal) && OtherDoctype().IsMatch(svg);

    /// <summary>A DOCTYPE that is more than a name and the address of a standard at www.w3.org.</summary>
    [GeneratedRegex("""<!DOCTYPE(?!\s+[^\s<>\['"]+(\s+(PUBLIC\s+("[^"]*"|'[^']*')|SYSTEM)\s+("https?://www\.w3\.org/[^"]*"|'https?://www\.w3\.org/[^']*'))?\s*>)""", RegexOptions.CultureInvariant)]
    private static partial Regex OtherDoctype();

    /// <summary>
    /// Checked before the file is loaded: with very deep nesting, reading the loaded file takes minutes
    /// or overflows the stack, which ends the whole app.
    /// </summary>
    private static bool IsTooDeep(byte[] content, XmlReaderSettings settings)
    {
        using var reader = XmlReader.Create(new MemoryStream(content), settings);
        while (reader.Read())
        {
            if (reader.Depth > MaxSvgDepth)
            {
                return true;
            }
        }
        return false;
    }
}
