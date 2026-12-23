using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace PromptToInvoice.Application.Profiles;

/// <summary>
/// Checks an uploaded logo (PROF-05). The type is read from the content, never from the file name or the browser.
/// </summary>
public static class LogoFile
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

        ReadOnlySpan<byte> start = content;
        if (start.StartsWith<byte>([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return CheckPicture(content, "image/png", PictureSize.OfPng(content));
        }
        if (start.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
        {
            return CheckPicture(content, "image/jpeg", PictureSize.OfJpg(content));
        }
        return CheckSvg(content);
    }

    private static (Logo?, string?) CheckPicture(byte[] content, string contentType, (int Width, int Height)? size) => size switch
    {
        null => (null, Damaged),
        var (width, height) when (long)width * height > MaxPixels => (null, TooManyPixels),
        _ => (new Logo(content, contentType), null),
    };

    private static (Logo?, string?) CheckSvg(byte[] content)
    {
        // UTF-16 would hide the DOCTYPE from the check below. SVG files are UTF-8 in practice.
        if (content.Contains((byte)0))
        {
            return (null, WrongType);
        }

        XDocument svg;
        try
        {
            // A DOCTYPE can declare entities, and attributes such as onload that only the browser would see.
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            if (IsTooDeep(content, settings))
            {
                return (null, UnsafeSvg);
            }
            using var reader = XmlReader.Create(new MemoryStream(content), settings);
            svg = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            // Refused either way. This only chooses the message that helps the user.
            return (null, Encoding.UTF8.GetString(content).Contains("<!DOCTYPE svg", StringComparison.Ordinal) ? UnsafeSvg : WrongType);
        }

        if (svg.Root!.Name.LocalName != "svg" || svg.Root.Name.NamespaceName != SvgRules.Svg)
        {
            return (null, WrongType);
        }

        return SvgRules.IsSafe(svg) ? (new Logo(content, "image/svg+xml"), null) : (null, UnsafeSvg);
    }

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
