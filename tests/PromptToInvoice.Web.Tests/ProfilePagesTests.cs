using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Domain.Profiles;
using PromptToInvoice.Domain.Shared;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Web.Tests;

/// <summary>PROF-01..07.</summary>
[Collection(WebAppCollection.Name)]
public sealed class ProfilePagesTests(WebAppFixture app)
{
    private static readonly byte[] Svg = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"9\" height=\"9\"/></svg>");

    [Theory]
    [InlineData("/")]
    [InlineData("/Clients")]
    [InlineData("/Clients/Create")]
    [InlineData("/AccountSettings/ChangePassword")]
    public async Task Without_a_profile_every_page_leads_to_the_profile_form(string url)
    {
        var browser = await app.LogInAsync(profile: false);

        var reply = await browser.GetAsync(url);

        Assert.Equal((HttpStatusCode.Redirect, "/Profile"), (reply.Status, reply.Location));
    }

    [Fact]
    public async Task Without_a_profile_the_user_can_still_log_out()
    {
        var browser = await app.LogInAsync(profile: false);

        await browser.PostAsync("/Account/Logout", [], formUrl: "/Profile");

        Assert.StartsWith("https://localhost/Account/Login", (await browser.GetAsync("/Profile")).Location);
    }

    [Fact]
    public async Task New_form_is_filled_with_the_defaults()
    {
        var page = (await (await app.LogInAsync(profile: false)).GetAsync("/Profile")).Text;

        Assert.Contains("<option selected=\"selected\" value=\"USD\">", page);
        Assert.Contains("value=\"30\"", page);
        Assert.Contains("<option value=\"1\" selected=\"selected\">A4", page);
        Assert.Contains("<option value=\"3\" selected=\"selected\">yyyy-MM-dd", page);
        Assert.Contains("value=\"#1F4E79\"", page);
    }

    [Fact]
    public async Task Saving_the_profile_opens_the_app()
    {
        var browser = await app.LogInAsync(profile: false);

        var reply = await browser.PostAsync("/Profile", Form());

        Assert.Equal((HttpStatusCode.Redirect, "/"), (reply.Status, reply.Location));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Clients")).Status);
        var saved = await ProfileOfAsync(browser);
        Assert.Equal(("Studio Ltd", "JPY", 14, "Asia/Kolkata", PageSize.UsLetter, DateFormat.DayMonthYear, "#A1B2C3"),
            (saved.Name, saved.DefaultCurrency, saved.DefaultPaymentTermsDays, saved.TimeZoneId, saved.PageSize, saved.DateFormat, saved.AccentColor));
    }

    [Theory]
    [InlineData("Name", "")]
    [InlineData("Address", "")]
    [InlineData("Email", "not-an-email")]
    [InlineData("DefaultCurrency", "XXX")]
    [InlineData("DefaultPaymentTermsDays", "-1")]
    [InlineData("DefaultPaymentTermsDays", "")]
    [InlineData("TimeZoneId", "Mars/Base")]
    [InlineData("TimeZoneId", "")]
    [InlineData("PageSize", "9")]
    [InlineData("DateFormat", "0")]
    [InlineData("AccentColor", "red")]
    public async Task Wrong_values_are_refused(string field, string value)
    {
        var browser = await app.LogInAsync(profile: false);
        var form = Form();
        form[field] = value;

        var reply = await browser.PostAsync("/Profile", form);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.Contains("field-validation-error", reply.Text);
        Assert.Equal("/Profile", (await browser.GetAsync("/Clients")).Location);
    }

    [Fact]
    public async Task Logo_is_stored_kept_and_removed()
    {
        var browser = await app.LogInAsync();
        await browser.PostAsync("/Profile", Form(), Svg);

        using (var logo = await browser.Http.GetAsync("/Profile/Logo"))
        {
            Assert.Equal("image/svg+xml", logo.Content.Headers.ContentType!.MediaType);
            Assert.Contains("sandbox", logo.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Equal(Svg, await logo.Content.ReadAsByteArrayAsync());
        }

        await browser.PostAsync("/Profile", Form()); // saving without a new file keeps it
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Profile/Logo")).Status);

        var remove = Form();
        remove["RemoveLogo"] = "true";
        await browser.PostAsync("/Profile", remove);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Profile/Logo")).Status);
    }

    [Fact]
    public async Task Logo_over_1_MB_is_refused()
    {
        var browser = await app.LogInAsync();

        var reply = await browser.PostAsync("/Profile", Form(), new byte[1024 * 1024 + 1]);

        Assert.Contains("at most 1 MB.</span>", reply.Text);
    }

    [Fact]
    public async Task Another_users_logo_is_not_shown()
    {
        var alice = await app.LogInAsync();
        await alice.PostAsync("/Profile", Form(), Svg);
        var bob = await app.LogInAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync("/Profile/Logo")).Status);
    }

    [Fact]
    public async Task Sending_the_new_form_twice_at_once_makes_one_profile()
    {
        var browser = await app.LogInAsync(profile: false);

        var replies = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => browser.PostAsync("/Profile", Form())));

        Assert.All(replies, r => Assert.Equal(HttpStatusCode.Redirect, r.Status));
        await ProfileOfAsync(browser); // fails when there is more than one
    }

    private static Dictionary<string, string> Form() => new()
    {
        ["Name"] = " Studio Ltd ", ["Address"] = "1 Main Street\nBerlin", ["Email"] = "hello@example.test",
        ["DefaultCurrency"] = "JPY", ["DefaultPaymentTermsDays"] = "14", ["TimeZoneId"] = "Asia/Kolkata",
        ["PageSize"] = "2", ["DateFormat"] = "2", ["AccentColor"] = "#a1b2c3",
    };

    private Task<BusinessProfile> ProfileOfAsync(Browser browser) => app.WithDbAsync(async db =>
    {
        var userId = (await db.Users.SingleAsync(u => u.Email == browser.Email)).Id;
        return await db.BusinessProfiles.IgnoreQueryFilters([QueryFilters.Tenant]).SingleAsync(p => p.UserId == userId);
    });
}
