using System.Text;
using PromptToInvoice.Application.Profiles;

namespace PromptToInvoice.Application.Tests.Profiles;

/// <summary>PROF-05: PNG, JPG or SVG, at most 1 MB, and nothing in an SVG that runs or loads anything.</summary>
public class LogoFileTests
{
    private static readonly byte[] PngStart = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void Type_is_read_from_the_content()
    {
        Assert.Equal("image/png", LogoFile.Check([.. PngStart, 1, 2]).Logo!.ContentType);
        Assert.Equal("image/jpeg", LogoFile.Check([0xFF, 0xD8, 0xFF, 0xE0]).Logo!.ContentType);
        Assert.Equal("image/svg+xml", CheckSvg("<rect/>").Logo!.ContentType);
    }

    [Fact]
    public void Limit_is_exactly_1_MB()
    {
        var content = new byte[LogoFile.MaxBytes];
        PngStart.CopyTo(content, 0);

        Assert.NotNull(LogoFile.Check(content).Logo);
        Assert.Equal(LogoFile.TooLarge, LogoFile.Check([.. content, 0]).Error);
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
    public void Svg_that_runs_or_loads_something_is_refused(string inner) =>
        Assert.Equal(LogoFile.UnsafeSvg, CheckSvg(inner).Error);

    [Fact]
    public void Svg_with_entities_is_refused()
    {
        var svg = "<!DOCTYPE svg [<!ENTITY a 'aaaa'>]><svg xmlns='http://www.w3.org/2000/svg'/>";

        Assert.Equal(LogoFile.UnsafeSvg, LogoFile.Check(Encoding.UTF8.GetBytes(svg)).Error);
    }

    [Theory]
    [InlineData("<defs><linearGradient id='g'/></defs><rect fill='url(#g)'/><use href='#g'/>")]
    [InlineData("<rect fill=\"url('#g')\"/>")]
    [InlineData("<image href='data:image/png;base64,AAAA'/>")]
    [InlineData("<style>.a { fill: #1F4E79; }</style><rect class='a'/>")]
    public void Normal_svg_is_accepted(string inner) => Assert.Null(CheckSvg(inner).Error);

    private static (Logo? Logo, string? Error) CheckSvg(string inner) =>
        LogoFile.Check(Encoding.UTF8.GetBytes($"<svg xmlns='http://www.w3.org/2000/svg'>{inner}</svg>"));
}
