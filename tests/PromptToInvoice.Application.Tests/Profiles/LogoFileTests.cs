using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using PromptToInvoice.Application.Profiles;

namespace PromptToInvoice.Application.Tests.Profiles;

/// <summary>PROF-05: PNG, JPG or SVG, at most 1 MB, and nothing in an SVG that runs or loads anything.</summary>
public class LogoFileTests
{
    /// <summary>Real pictures of 1 x 1 pixel. In the PNG the width and height are at bytes 16 to 23, in the JPG at 7 to 10.</summary>
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
    private static readonly byte[] Jpg =
        [0xFF, 0xD8, 0xFF, 0xC0, 0, 11, 8, 0, 1, 0, 1, 1, 1, 0x11, 0, 0xFF, 0xDA, 0, 8, 1, 1, 0, 0, 63, 0, 0x2A, 0xFF, 0xD9];

    [Fact]
    public void Type_is_read_from_the_content()
    {
        Assert.Equal("image/png", LogoFile.Check(Png).Logo!.ContentType);
        Assert.Equal("image/jpeg", LogoFile.Check(Jpg).Logo!.ContentType);
        Assert.Equal("image/svg+xml", CheckSvg("<rect/>").Logo!.ContentType);
    }

    [Fact]
    public void Limit_is_exactly_1_MB()
    {
        var content = new byte[LogoFile.MaxBytes];
        Png.CopyTo(content, 0);

        Assert.NotNull(LogoFile.Check(content).Logo);
        Assert.Equal(LogoFile.TooLarge, LogoFile.Check([.. content, 0]).Error);
    }

    [Fact]
    public void Picture_that_is_cut_off_is_refused()
    {
        for (var length = 8; length < Png.Length; length++)
        {
            Assert.Equal(LogoFile.Damaged, LogoFile.Check(Png[..length]).Error);
        }
        for (var length = 3; length < Jpg.Length; length++)
        {
            Assert.Equal(LogoFile.Damaged, LogoFile.Check(Jpg[..length]).Error);
        }
    }

    /// <summary>A small file can hold a huge picture, which would need a lot of memory to draw.</summary>
    [Theory]
    [InlineData(5000, 5000, null)]
    [InlineData(5000, 5001, LogoFile.TooManyPixels)]
    [InlineData(65535, 65535, LogoFile.TooManyPixels)]
    [InlineData(0, 10, LogoFile.Damaged)]
    public void Picture_size_in_pixels_is_limited(int width, int height, string? error)
    {
        byte[] png = [.. Png], jpg = [.. Jpg];
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);
        BinaryPrimitives.WriteUInt16BigEndian(jpg.AsSpan(7), (ushort)height);
        BinaryPrimitives.WriteUInt16BigEndian(jpg.AsSpan(9), (ushort)width);

        Assert.Equal(error, LogoFile.Check(png).Error);
        Assert.Equal(error, LogoFile.Check(jpg).Error);
    }

    /// <summary>Deep nesting once ended the whole app (style) or kept it busy for minutes (g).</summary>
    [Theory]
    [InlineData("g", 50, null)]
    [InlineData("g", 60_000, LogoFile.UnsafeSvg)]
    [InlineData("style", 60_000, LogoFile.UnsafeSvg)]
    public void Deeply_nested_svg_is_refused_quickly(string tag, int depth, string? error)
    {
        var inner = string.Concat(Enumerable.Repeat($"<{tag}>", depth)) + string.Concat(Enumerable.Repeat($"</{tag}>", depth));
        var clock = Stopwatch.StartNew();

        Assert.Equal(error, CheckSvg(inner).Error);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2), $"Took {clock.Elapsed}");
    }

    [Theory]
    [InlineData("")]
    [InlineData("GIF89a")]
    [InlineData("<html><body/></html>")]
    [InlineData("<svg>no namespace</svg>")]
    public void Other_files_are_refused(string content) =>
        Assert.Equal(LogoFile.WrongType, LogoFile.Check(Encoding.UTF8.GetBytes(content)).Error);

    [Fact]
    public void Utf16_svg_is_refused() =>
        Assert.Equal(LogoFile.WrongType, LogoFile.Check([0xFF, 0xFE, .. Encoding.Unicode.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'/>")]).Error);

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<rect onclick='alert(1)'/>")]
    [InlineData("<foreignObject/>")]
    [InlineData("<image href='https://evil.example/x.png'/>")]
    [InlineData("<image xmlns:x='http://www.w3.org/1999/xlink' x:href='file:///c:/secret'/>")]
    [InlineData("<image href='data:image/svg+xml;base64,AAAA'/>")]
    [InlineData("<a href='javascript:alert(1)'><rect/></a>")]
    [InlineData("<rect style='fill:url(https://evil.example/x)'/>")]
    [InlineData("<style>@import 'https://evil.example/x.css';</style>")]
    [InlineData("<style>@\\69mport 'https://evil.example/x.css';</style>")]
    [InlineData("<style>@im<title>x</title>port 'https://evil.example/x.css';</style>")]
    [InlineData("<rect style='fill:\\75rl(https://evil.example/x)'/>")]
    [InlineData("<rect style='mask-image:image-set(\"https://evil.example/x.png\" 1x)'/>")]
    [InlineData("<image href='#a'><set attributeName='href' to='https://evil.example/x.png'/></image>")]
    [InlineData("<image href='#a'><animate attributeName='href' values='https://evil.example/x.png'/></image>")]
    [InlineData("<g xml:base='https://evil.example/'><use href='#a'/></g>")]
    [InlineData("<metadata><img xmlns='http://www.w3.org/1999/xhtml' srcset='https://evil.example/x.png'/></metadata>")]
    [InlineData("<style>/* url(# */ rect{fill:url(https://evil.example/x)}</style>")]
    [InlineData("<style>a{content:\"url(#\";background:url(https://evil.example/x)}</style>")]
    [InlineData("<rect style='/*url(#*/fill:url(https://evil.example/x)'/>")]
    [InlineData("<rect style='fill:url(data:image/png,url(https://evil.example/x)'/>")]
    [InlineData("<unknown/>")]
    [InlineData("<rect unknown='1'/>")]
    public void Svg_that_runs_or_loads_something_is_refused(string inner) =>
        Assert.Equal(LogoFile.UnsafeSvg, CheckSvg(inner).Error);

    /// <summary>Declarations in a DOCTYPE can add attributes such as onload that only the browser sees.</summary>
    [Theory]
    [InlineData("<!DOCTYPE svg [<!ENTITY a 'aaaa'>]>")]
    [InlineData("<!DOCTYPE svg [<!ATTLIST svg onload CDATA 'alert(1)'>]>")]
    [InlineData("<!DOCTYPE svg PUBLIC '-//W3C//DTD SVG 1.1//EN' 'http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd' [<!ENTITY a 'aaaa'>]>")]
    [InlineData("<!DOCTYPE svg [<!ENTITY % a 'aaaa'><!ENTITY % b '%a;%a;'> %b;]>")]
    [InlineData("<!DOCTYPE svg []>")]
    [InlineData("<!DOCTYPE svg SYSTEM 'https://evil.example/x.dtd'>")]
    [InlineData("<!DOCTYPE svg PUBLIC '-//W3C//DTD SVG 1.1//EN' 'https://www.w3.org.evil.example/x.dtd'>")]
    [InlineData("<!-- <!DOCTYPE svg> --><!DOCTYPE svg [<!ENTITY a 'aaaa'>]>")]
    public void Svg_with_declarations_or_another_address_in_the_doctype_is_refused(string doctype) =>
        Assert.Equal(LogoFile.UnsafeSvg, LogoFile.Check(Encoding.UTF8.GetBytes(doctype + "<svg xmlns='http://www.w3.org/2000/svg'/>")).Error);

    /// <summary>Reading these declarations would keep the app busy for minutes, so they are refused unread.</summary>
    [Fact]
    public void Svg_with_huge_declarations_is_refused_quickly()
    {
        var choices = string.Concat(Enumerable.Repeat("|a", 400_000));
        var clock = Stopwatch.StartNew();

        Assert.Equal(LogoFile.UnsafeSvg, LogoFile.Check(Encoding.UTF8.GetBytes(
            $"<!DOCTYPE svg [<!ELEMENT svg (a{choices})*>]><svg xmlns='http://www.w3.org/2000/svg'/>")).Error);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2), $"Took {clock.Elapsed}");
    }

    /// <summary>Many drawing programs write this line. It only names the SVG standard, and nothing is downloaded.</summary>
    [Theory]
    [InlineData("<!DOCTYPE svg>")]
    [InlineData("<!DOCTYPE svg PUBLIC '-//W3C//DTD SVG 1.1//EN' 'http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd'>")]
    [InlineData("<!DOCTYPE svg PUBLIC '-//W3C//DTD SVG 20010904//EN' 'http://www.w3.org/TR/2001/REC-SVG-20010904/DTD/svg10.dtd'>")]
    public void Svg_with_a_plain_doctype_is_accepted(string doctype) =>
        Assert.Null(LogoFile.Check(Encoding.UTF8.GetBytes(
            "<?xml version='1.0' standalone='no'?>" + doctype + "<svg xmlns='http://www.w3.org/2000/svg'><title>A &amp; B &#169;</title></svg>")).Error);

    /// <summary>The limit counts all pictures in the file together, however they are embedded.</summary>
    [Theory]
    [InlineData("<image href='{0}'/>", 5000, 5000, null)]
    [InlineData("<image href='{0}'/>", 5000, 5001, LogoFile.TooManyPixels)]
    [InlineData("<image xmlns:x='http://www.w3.org/1999/xlink' x:href='{0}'/>", 5000, 5001, LogoFile.TooManyPixels)]
    [InlineData("<rect style='mask-image:url(\"{0}\")'/>", 5000, 5001, LogoFile.TooManyPixels)]
    [InlineData("<style>rect{{mask-image:url({0})}}</style>", 5000, 5001, LogoFile.TooManyPixels)]
    [InlineData("<image href='{0}'/><image href='{0}'/>", 5000, 2500, null)]
    [InlineData("<image href='{0}'/><image href='{0}'/>", 5000, 2501, LogoFile.TooManyPixels)]
    [InlineData("<image href='{0}'/><rect style='mask-image:url({0})'/>", 5000, 2501, LogoFile.TooManyPixels)]
    [InlineData("<image href='{0}'/>", 0, 10, LogoFile.Damaged)]
    public void Pictures_inside_an_svg_are_checked_too(string inner, int width, int height, string? error)
    {
        byte[] png = [.. Png];
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);

        Assert.Equal(error, CheckSvg(string.Format(inner, "data:image/png;base64," + Convert.ToBase64String(png))).Error);
    }

    [Fact]
    public void Picture_inside_an_svg_can_be_written_in_the_ways_programs_do()
    {
        var png = Convert.ToBase64String(Png);

        Assert.Null(CheckSvg($"<image href='data:image/jpeg;base64,{Convert.ToBase64String(Jpg)}'/>").Error);
        Assert.Null(CheckSvg($"<image href='data:image/png;base64,\n{png[..40]}\n {png[40..]}\n'/>").Error); // Inkscape breaks the lines
        Assert.Null(CheckSvg($"<image href='data:image/png;base64,{png.TrimEnd('=')}'/>").Error);
        Assert.Null(CheckSvg($"<image href='data:image/png;base64,{Uri.EscapeDataString(png)}'/>").Error);
    }

    [Theory]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("data:image/png;base64,***")]
    [InlineData("data:image/png,AAAA")]
    [InlineData("data:image/png")]
    public void Damaged_picture_inside_an_svg_is_refused(string picture) =>
        Assert.Equal(LogoFile.Damaged, CheckSvg($"<image href='{picture}'/>").Error);

    [Theory]
    [InlineData("<defs><linearGradient id='g'/></defs><rect fill='url(#g)'/><use href='#g'/>")]
    [InlineData("<rect fill=\"url('#g')\"/>")]
    [InlineData("<style>.a { fill: #1F4E79; }</style><rect class='a'/>")]
    [InlineData("<style>/* brand */ .a { fill: url( '#g' ); stroke: url(#h) }</style><rect class='a'/>")]
    [InlineData("<g id='Layer_1' data-name='Layer 1' xml:space='preserve' aria-label='Acme (India)'><path d='M0 0L9 9Z' fill-rule='evenodd'/></g>")]
    [InlineData("<filter id='f' color-interpolation-filters='sRGB'><feGaussianBlur stdDeviation='2'/></filter><g filter='url(#f)'/>")]
    [InlineData("<n:namedview xmlns:n='http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd' pagecolor='#ffffff'/>")]
    [InlineData("<metadata><r:RDF xmlns:r='http://www.w3.org/1999/02/22-rdf-syntax-ns#' r:about=''/></metadata>")]
    public void Normal_svg_is_accepted(string inner) => Assert.Null(CheckSvg(inner).Error);

    private static (Logo? Logo, string? Error) CheckSvg(string inner) =>
        LogoFile.Check(Encoding.UTF8.GetBytes($"<svg xmlns='http://www.w3.org/2000/svg'>{inner}</svg>"));
}
