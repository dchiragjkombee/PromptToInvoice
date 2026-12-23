using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PromptToInvoice.Application.Profiles;

/// <summary>
/// What an SVG logo may contain (PROF-05). Only known drawing elements and attributes are allowed,
/// so anything that runs, animates or loads something is refused without having to be listed.
/// </summary>
internal static partial class SvgRules
{
    public const string Svg = "http://www.w3.org/2000/svg";
    private const string XLink = "http://www.w3.org/1999/xlink";

    private static readonly HashSet<string> Elements = Words("""
        svg g defs symbol use switch title desc metadata style
        path rect circle ellipse line polyline polygon image text tspan textPath
        linearGradient radialGradient stop pattern clipPath mask marker filter
        feBlend feColorMatrix feComponentTransfer feComposite feConvolveMatrix feDiffuseLighting
        feDisplacementMap feDistantLight feDropShadow feFlood feFuncA feFuncB feFuncG feFuncR
        feGaussianBlur feImage feMerge feMergeNode feMorphology feOffset fePointLight
        feSpecularLighting feSpotLight feTile feTurbulence
        """);

    private static readonly HashSet<string> Attributes = Words("""
        id class style lang role tabindex type media version baseProfile viewBox preserveAspectRatio zoomAndPan
        x y x1 y1 x2 y2 dx dy cx cy r rx ry fx fy fr width height d points pathLength transform rotate
        href offset gradientUnits gradientTransform spreadMethod
        patternUnits patternContentUnits patternTransform clipPathUnits maskUnits maskContentUnits
        markerUnits markerWidth markerHeight refX refY orient textLength lengthAdjust startOffset method spacing side
        requiredFeatures requiredExtensions systemLanguage
        filterUnits primitiveUnits filterRes in in2 result mode operator k1 k2 k3 k4 values tableValues slope
        intercept amplitude exponent stdDeviation edgeMode kernelMatrix kernelUnitLength order divisor bias
        targetX targetY preserveAlpha surfaceScale diffuseConstant specularConstant specularExponent
        limitingConeAngle pointsAtX pointsAtY pointsAtZ z azimuth elevation scale xChannelSelector
        yChannelSelector radius baseFrequency numOctaves seed stitchTiles
        alignment-baseline baseline-shift clip clip-path clip-rule color color-interpolation
        color-interpolation-filters color-profile color-rendering cursor direction display dominant-baseline
        enable-background fill filter fill-opacity fill-rule flood-color flood-opacity font font-family
        font-feature-settings font-kerning font-size font-size-adjust font-stretch font-style font-variant
        font-variation-settings font-weight glyph-orientation-horizontal glyph-orientation-vertical
        image-rendering isolation kerning letter-spacing lighting-color line-height marker marker-end marker-mid
        marker-start mask mask-type mix-blend-mode opacity overflow paint-order pointer-events shape-rendering
        solid-color solid-opacity stop-color stop-opacity stroke stroke-dasharray stroke-dashoffset
        stroke-linecap stroke-linejoin stroke-miterlimit stroke-opacity stroke-width text-align text-anchor
        text-decoration text-overflow text-rendering transform-origin unicode-bidi vector-effect visibility
        white-space word-spacing writing-mode
        """);

    /// <summary>Notes that drawing programs such as Inkscape leave in the file. Browsers ignore them.</summary>
    private static readonly HashSet<string> EditorNamespaces = Words("""
        http://www.inkscape.org/namespaces/inkscape
        http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd
        http://www.w3.org/1999/02/22-rdf-syntax-ns#
        http://purl.org/dc/elements/1.1/
        http://creativecommons.org/ns#
        http://web.resource.org/cc/
        http://www.bohemiancoding.com/sketch/ns
        http://www.serif.com/
        """);

    public static bool IsSafe(XDocument svg) =>
        !svg.DescendantNodes().OfType<XProcessingInstruction>().Any()
        && svg.Descendants().All(IsSafe);

    /// <summary>The PNG and JPG pictures inside the file, with null for one that cannot be read.</summary>
    public static IEnumerable<byte[]?> EmbeddedPictures(XDocument svg) =>
        svg.Descendants()
            .SelectMany(e => e.Attributes().Select(a => a.Value).Concat(e.Name.LocalName == "style" ? [e.Value] : []))
            .SelectMany(text => PictureData().Matches(text))
            .Select(m => Decode(m.Value));

    private static byte[]? Decode(string dataUri)
    {
        var comma = dataUri.IndexOf(',');
        if (comma < 0 || !dataUri.AsSpan(0, comma).TrimEnd().EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Browsers accept line breaks, %-codes and a missing "=" at the end.
        var base64 = string.Concat(Uri.UnescapeDataString(dataUri[(comma + 1)..]).Where(c => !char.IsWhiteSpace(c))).TrimEnd('=');
        var bytes = new byte[base64.Length];
        return Convert.TryFromBase64String(base64.PadRight((base64.Length + 3) / 4 * 4, '='), bytes, out var length)
            ? bytes[..length]
            : null;
    }

    private static bool IsSafe(XElement element)
    {
        if (element.Name.NamespaceName != Svg)
        {
            return EditorNamespaces.Contains(element.Name.NamespaceName);
        }

        // Elements inside <style> would split its text, so the browser could read other CSS than is checked here.
        if (element.Name.LocalName == "style" && (element.HasElements || !IsSafeCss(element.Value)))
        {
            return false;
        }
        return Elements.Contains(element.Name.LocalName)
               && element.Attributes().Where(a => !a.IsNamespaceDeclaration).All(IsSafe);
    }

    private static bool IsSafe(XAttribute attribute)
    {
        var name = attribute.Name.LocalName;
        var ns = attribute.Name.NamespaceName;
        if (ns == XNamespace.Xml.NamespaceName)
        {
            // Not xml:base, which would turn a reference such as #a into a link to another file.
            return name is "space" or "lang" or "id";
        }
        if (ns == XLink)
        {
            return name != "href" || IsInternal(attribute.Value);
        }
        if (ns.Length > 0)
        {
            return EditorNamespaces.Contains(ns);
        }
        if (name.StartsWith("data-", StringComparison.Ordinal) || name.StartsWith("aria-", StringComparison.Ordinal))
        {
            return true;
        }
        return Attributes.Contains(name)
               && (name != "href" || IsInternal(attribute.Value))
               && IsSafeCss(attribute.Value);
    }

    /// <summary>A backslash can spell a CSS word in a way that this check would not recognise.</summary>
    private static bool IsSafeCss(string css) =>
        !css.Contains('\\')
        && !css.Contains("@import", StringComparison.OrdinalIgnoreCase)
        && !LoadingFunction().IsMatch(css)
        && UrlFunction().Matches(css).All(m => IsInternal(css.AsSpan(m.Index + m.Length)));

    /// <summary>A reference inside the same file, or an embedded picture.</summary>
    private static bool IsInternal(ReadOnlySpan<char> reference)
    {
        var value = reference.TrimStart();
        return value.StartsWith('#')
               || value.StartsWith("data:image/png", StringComparison.OrdinalIgnoreCase)
               || value.StartsWith("data:image/jpeg", StringComparison.OrdinalIgnoreCase);
    }

    private static HashSet<string> Words(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Finds every "url(", also in comments and strings. Skipping to the closing bracket instead
    /// would let a harmless one in a comment hide the real one after it.
    /// </summary>
    [GeneratedRegex(@"url\(\s*['""]?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlFunction();

    [GeneratedRegex(@"data:image/(png|jpeg)[^'""()]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PictureData();

    /// <summary>CSS functions that load a file from a plain string, without url().</summary>
    [GeneratedRegex(@"\b(image-set|image|src)\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LoadingFunction();
}
