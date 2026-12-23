using PromptToInvoice.Application.Profiles;

namespace PromptToInvoice.Application.Tests.Profiles;

public class TimeZonesTests
{
    [Fact]
    public void List_has_only_valid_unique_ids()
    {
        Assert.True(TimeZones.Ids.Count > 100);
        Assert.Equal(TimeZones.Ids.Count, TimeZones.Ids.Distinct().Count());
        Assert.All(TimeZones.Ids, id => Assert.True(TimeZones.IsValid(id), id));
    }

    [Theory]
    [InlineData("Asia/Kolkata", true)]
    [InlineData("Asia/Calcutta", true)] // the name Chrome uses
    [InlineData("America/New_York", true)]
    [InlineData("India Standard Time", false)] // a Windows name
    [InlineData("Mars/Base", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_iana_ids_are_valid(string? id, bool expected) => Assert.Equal(expected, TimeZones.IsValid(id));
}
