using System.Net;
using Microsoft.EntityFrameworkCore;
using PromptToInvoice.Domain.Invoices;
using PromptToInvoice.Infrastructure.Persistence;

namespace PromptToInvoice.Web.Tests;

/// <summary>CLI-01..03, CLI-05, CLI-06.</summary>
[Collection(WebAppCollection.Name)]
public sealed class ClientPagesTests(WebAppFixture app)
{
    [Fact]
    public async Task Client_can_be_added_viewed_and_edited()
    {
        var browser = await app.LogInAsync();

        var url = await AddAsync(browser, new() { ["Name"] = " Acme <Corp> ", ["Email"] = "pay@example.test", ["Currency"] = "EUR" });
        var details = (await browser.GetAsync(url)).Text;
        Assert.Contains("Acme <Corp>", details);
        Assert.Contains("pay@example.test", details);

        await browser.PostAsync(EditUrl(url), new() { ["Name"] = "Acme GmbH", ["TaxId"] = "DE123" });
        details = (await browser.GetAsync(url)).Text;
        Assert.Contains("Acme GmbH", details);
        Assert.Contains("DE123", details);
        Assert.DoesNotContain("pay@example.test", details);
        Assert.Contains("Acme GmbH", (await browser.GetAsync("/Clients")).Text);
    }

    [Theory]
    [InlineData("Name", " ")]
    [InlineData("Email", "not-an-email")]
    [InlineData("Currency", "XXX")]
    public async Task Wrong_values_are_refused(string field, string value)
    {
        var browser = await app.LogInAsync();
        var form = new Dictionary<string, string> { ["Name"] = "Acme" };
        form[field] = value;

        var reply = await browser.PostAsync("/Clients/Create", form);

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.Contains("field-validation-error", reply.Text);
    }

    [Fact]
    public async Task Same_name_is_refused_for_one_user_but_not_for_another()
    {
        var alice = await app.LogInAsync();
        var bob = await app.LogInAsync();
        await AddAsync(alice, new() { ["Name"] = "Acme" });
        var other = await AddAsync(alice, new() { ["Name"] = "Other" });

        Assert.Contains("already have a client", (await alice.PostAsync("/Clients/Create", new() { ["Name"] = "ACME " })).Text);
        Assert.Contains("already have a client", (await alice.PostAsync(EditUrl(other), new() { ["Name"] = "acme" })).Text);

        // Saving a client under its own name, and the same name for another user, both work.
        Assert.Equal(HttpStatusCode.Redirect, (await alice.PostAsync(EditUrl(other), new() { ["Name"] = "OTHER" })).Status);
        await AddAsync(bob, new() { ["Name"] = "Acme" });
    }

    /// <summary>The database's default rules ignore emoji and some scripts, so these counted as the same name.</summary>
    [Theory]
    [InlineData("Alpha 😀", "Alpha")]
    [InlineData("😀", "🎉")]
    [InlineData("ខ្មែរ", "ភាសា")]
    [InlineData("રામ", "શ્યામ")]
    public async Task Different_names_in_any_script_are_accepted(string first, string second)
    {
        var browser = await app.LogInAsync();

        await AddAsync(browser, new() { ["Name"] = first });
        await AddAsync(browser, new() { ["Name"] = second });
    }

    [Fact]
    public async Task Another_users_client_cannot_be_opened_changed_or_deleted()
    {
        var alice = await app.LogInAsync();
        var bob = await app.LogInAsync();
        var url = await AddAsync(alice, new() { ["Name"] = "Acme" });

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync(url)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync(EditUrl(url))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PostAsync(EditUrl(url), new() { ["Name"] = "Mine" }, formUrl: "/Clients/Create")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PostAsync(DeleteUrl(url), [], formUrl: "/Clients/Create")).Status);
        Assert.DoesNotContain("Acme", (await bob.GetAsync("/Clients")).Text);
        Assert.Contains("Acme", (await alice.GetAsync(url)).Text);
    }

    [Fact]
    public async Task Client_without_invoices_can_be_deleted()
    {
        var browser = await app.LogInAsync();
        var url = await AddAsync(browser, new() { ["Name"] = "Acme" });

        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(DeleteUrl(url), [])).Status);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(url)).Status);
    }

    [Fact]
    public async Task Deleting_a_client_several_times_at_once_gives_no_error()
    {
        var browser = await app.LogInAsync();
        var url = await AddAsync(browser, new() { ["Name"] = "Acme" });

        var replies = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => browser.PostAsync(DeleteUrl(url), [], formUrl: "/Clients/Create")));

        Assert.Single(replies, r => r.Status == HttpStatusCode.Redirect);
        Assert.All(replies, r => Assert.Contains(r.Status, new[] { HttpStatusCode.Redirect, HttpStatusCode.NotFound }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // a deleted Draft is still in the database
    public async Task Client_with_an_invoice_cannot_be_deleted(bool deletedDraft)
    {
        var browser = await app.LogInAsync();
        var url = await AddAsync(browser, new() { ["Name"] = "Acme" });
        await app.WithDbAsync(async db =>
        {
            var id = int.Parse(url.Split('/')[^1]);
            var client = await db.Clients.IgnoreQueryFilters([QueryFilters.Tenant]).SingleAsync(c => c.Id == id);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            db.Invoices.Add(new Invoice
            {
                UserId = client.UserId, ClientId = id, Status = InvoiceStatus.Draft, Source = InvoiceSource.Manual, IssueDate = today,
                DueDate = today, Currency = "USD", IsDeleted = deletedDraft, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            return await db.SaveChangesAsync();
        });

        var reply = await browser.PostAsync(DeleteUrl(url), []);

        Assert.Contains("cannot be deleted", reply.Text);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(url)).Status);
    }

    /// <summary>Adds a client and returns the address of its page.</summary>
    private static async Task<string> AddAsync(Browser browser, Dictionary<string, string> form)
    {
        var reply = await browser.PostAsync("/Clients/Create", form);
        Assert.Equal(HttpStatusCode.Redirect, reply.Status);
        return reply.Location!;
    }

    private static string EditUrl(string detailsUrl) => detailsUrl.Replace("Details", "Edit");

    private static string DeleteUrl(string detailsUrl) => detailsUrl.Replace("Details", "Delete");
}
