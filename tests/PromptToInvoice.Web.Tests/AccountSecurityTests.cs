using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PromptToInvoice.Application.Abstractions;

namespace PromptToInvoice.Web.Tests;

/// <summary>The account pages must not reveal who has an account, and must slow down password guessing.</summary>
[Collection(WebAppCollection.Name)]
public sealed partial class AccountSecurityTests(WebAppFixture app)
{
    private const string WrongPassword = "Wrong#Pass1";
    private const string NewPassword = "Changed#Pass2";

    // ---------- Who has an account ----------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sign_up_answers_the_same_for_new_and_existing_email(bool confirmed)
    {
        var existing = await app.CreateAccountAsync(confirmed);
        var unknown = WebAppFixture.NewEmail();

        Assert.Equal(await RegisterAsync(unknown), await RegisterAsync(existing));

        // The owner of the address is told by email instead.
        await app.Emails.WaitForAsync(unknown);
        await app.Emails.WaitForAsync(existing);
    }

    [Fact]
    public async Task Sign_up_for_an_existing_email_does_not_change_its_password()
    {
        var existing = await app.CreateAccountAsync();

        await RegisterAsync(existing);

        Assert.True(await HasPasswordAsync(existing, WebAppFixture.Password));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_with_wrong_password_answers_the_same_for_unknown_and_existing_email(bool confirmed)
    {
        var existing = await app.CreateAccountAsync(confirmed);

        var unknownPage = await LoginAsync(app.CreateClient(Https), WebAppFixture.NewEmail(), WrongPassword);
        var existingPage = await LoginAsync(app.CreateClient(Https), existing, WrongPassword);

        Assert.Equal(unknownPage.Text, existingPage.Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_after_sign_up_answers_the_same_for_new_and_existing_email(bool confirmed)
    {
        // Signing up with someone's email and then logging in with that password must not show whether the sign-up
        // created the account.
        var existing = await app.CreateAccountAsync(confirmed);
        var unknown = WebAppFixture.NewEmail();
        await RegisterAsync(existing);
        await RegisterAsync(unknown);

        var existingPage = await LoginAsync(app.CreateClient(Https), existing, NewPassword);
        var unknownPage = await LoginAsync(app.CreateClient(Https), unknown, NewPassword);

        Assert.False(unknownPage.LoggedIn);
        Assert.Equal(existingPage.Text, unknownPage.Text);
    }

    [Fact]
    public async Task Failed_login_mentions_that_the_email_may_not_be_verified()
    {
        var email = await app.CreateAccountAsync(confirmed: false);

        var page = await LoginAsync(app.CreateClient(Https), email, WebAppFixture.Password);

        Assert.Contains("not verified", page.Text);
    }

    [Fact]
    public async Task Reset_with_a_bad_link_answers_the_same_for_unknown_and_existing_email()
    {
        var existing = await app.CreateAccountAsync();
        var code = Encode("not-a-real-token");

        Assert.Equal(await ResetAsync(WebAppFixture.NewEmail(), code), await ResetAsync(existing, code));
    }

    [Fact]
    public async Task Pages_that_send_email_do_not_wait_for_the_mail_server()
    {
        // Waiting only when the account exists would reveal it through the response time.
        var confirmed = await app.CreateAccountAsync();
        var unconfirmed = await app.CreateAccountAsync(confirmed: false);

        using (app.Emails.Hang())
        {
            await PostEmailAsync("/Account/ForgotPassword", confirmed).WaitAsync(TimeSpan.FromSeconds(10));
            await PostEmailAsync("/Account/ResendConfirmation", unconfirmed).WaitAsync(TimeSpan.FromSeconds(10));
        }

        await app.Emails.WaitForAsync(confirmed);
        await app.Emails.WaitForAsync(unconfirmed);
    }

    [Fact]
    public async Task Failed_login_checks_one_password_hash_whether_or_not_the_account_exists()
    {
        var confirmed = await app.CreateAccountAsync();
        var unconfirmed = await app.CreateAccountAsync(confirmed: false);
        var locked = await app.CreateAccountAsync();
        await FailFiveTimesAsync(app.CreateClient(Https), locked);

        foreach (var email in new[] { WebAppFixture.NewEmail(), confirmed, unconfirmed, locked })
        {
            var before = app.Hasher.Checks;
            await LoginAsync(app.CreateClient(Https), email, WrongPassword);
            Assert.Equal(1, app.Hasher.Checks - before);
        }
    }

    // ---------- Sign-up and verification (AUTH-01, AUTH-02) ----------

    [Fact]
    public async Task Verifying_the_email_replaces_a_password_chosen_by_someone_else()
    {
        // An attacker signed up first with the victim's email and knows that password.
        var victim = await app.CreateAccountAsync(confirmed: false);
        await RegisterAsync(victim);
        var link = LinkIn(await app.Emails.WaitForAsync(victim));

        await ChoosePasswordAsync(victim, link);

        Assert.False((await LoginAsync(app.CreateClient(Https), victim, WebAppFixture.Password)).LoggedIn);
        Assert.True((await LoginAsync(app.CreateClient(Https), victim, NewPassword)).LoggedIn);
    }

    [Fact]
    public async Task Opening_the_verification_link_alone_does_not_verify_the_email()
    {
        var email = await app.CreateAccountAsync(confirmed: false);
        await PostEmailAsync("/Account/ResendConfirmation", email);
        var link = LinkIn(await app.Emails.WaitForAsync(email));

        await app.CreateClient(Https).GetStringAsync(link.PathAndQuery);

        Assert.False(await IsConfirmedAsync(email));
    }

    [Fact]
    public async Task A_weak_password_does_not_verify_the_email_and_the_link_still_works()
    {
        var email = await app.CreateAccountAsync(confirmed: false);
        await PostEmailAsync("/Account/ResendConfirmation", email);
        var link = LinkIn(await app.Emails.WaitForAsync(email));

        await ChoosePasswordAsync(email, link, "weakpassword");
        Assert.False(await IsConfirmedAsync(email));

        await ChoosePasswordAsync(email, link);
        Assert.True(await IsConfirmedAsync(email));
    }

    [Fact]
    public async Task A_used_verification_link_cannot_change_the_password_again()
    {
        var email = await app.CreateAccountAsync(confirmed: false);
        await PostEmailAsync("/Account/ResendConfirmation", email);
        var link = LinkIn(await app.Emails.WaitForAsync(email));
        await ChoosePasswordAsync(email, link);

        var page = await app.CreateClient(Https).GetStringAsync(link.PathAndQuery);

        Assert.Contains("Link not valid", page);
        Assert.True(await HasPasswordAsync(email, NewPassword));
    }

    [Fact]
    public async Task Email_with_an_apostrophe_can_sign_up()
    {
        var email = $"o'brien.{WebAppFixture.NewEmail()}";

        await RegisterAsync(email);

        await app.Emails.WaitForAsync(email);
    }

    [Fact]
    public async Task Email_links_ignore_the_Host_header()
    {
        var email = await app.CreateAccountAsync();
        var client = app.CreateClient(new() { BaseAddress = new Uri("https://evil.example"), AllowAutoRedirect = false });

        await PostAsync(client, "/Account/ForgotPassword", email, new() { ["Email"] = email });

        Assert.Equal("https://localhost:7260", LinkIn(await app.Emails.WaitForAsync(email)).GetLeftPart(UriPartial.Authority));
    }

    // ---------- Password guessing ----------

    [Fact]
    public async Task Right_password_logs_in()
    {
        var email = await app.CreateAccountAsync();

        Assert.True((await LoginAsync(app.CreateClient(Https), email, WebAppFixture.Password)).LoggedIn);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var email = await app.CreateAccountAsync();
        var client = app.CreateClient(Https);
        var wrong = await FailFiveTimesAsync(client, email);

        var afterLock = await LoginAsync(client, email, WebAppFixture.Password);

        Assert.False(afterLock.LoggedIn);
        // Nothing on the page shows that this guess was the right one.
        Assert.Equal(wrong.Text, afterLock.Text);
    }

    [Fact]
    public async Task Resetting_the_password_unlocks_the_account()
    {
        var email = await app.CreateAccountAsync();
        var client = app.CreateClient(Https);
        await FailFiveTimesAsync(client, email);
        var token = await app.WithUsersAsync(async users =>
            await users.GeneratePasswordResetTokenAsync((await users.FindByEmailAsync(email))!));

        await ResetAsync(email, Encode(token));

        Assert.True((await LoginAsync(client, email, NewPassword)).LoggedIn);
    }

    // ---------- Changing the password (AUTH-07) ----------

    [Fact]
    public async Task Changing_the_password_replaces_the_old_one_and_keeps_the_user_logged_in()
    {
        var (email, client) = await LoggedInAsync(app);

        Assert.True((await ChangePasswordAsync(client, email, WebAppFixture.Password)).LoggedIn); // redirected: accepted

        Assert.True(await IsLoggedInAsync(client));
        Assert.True(await HasPasswordAsync(email, NewPassword));
        Assert.False(await HasPasswordAsync(email, WebAppFixture.Password));
    }

    [Fact]
    public async Task The_change_password_page_needs_a_login()
    {
        using var response = await app.CreateClient(Https).GetAsync(ChangePasswordUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task A_wrong_current_password_does_not_change_the_password()
    {
        var (email, client) = await LoggedInAsync(app);

        var page = await ChangePasswordAsync(client, email, WrongPassword);

        Assert.Contains("current password is not correct", page.Text);
        Assert.True(await HasPasswordAsync(email, WebAppFixture.Password));
    }

    [Fact]
    public async Task A_weak_new_password_is_refused()
    {
        var (email, client) = await LoggedInAsync(app);

        await ChangePasswordAsync(client, email, WebAppFixture.Password, "weakpassword");

        Assert.True(await HasPasswordAsync(email, WebAppFixture.Password));
    }

    [Fact]
    public async Task Five_wrong_current_passwords_pause_changing_the_password()
    {
        // Someone at an unlocked computer must not be able to keep guessing here.
        var (email, client) = await LoggedInAsync(app);
        for (var i = 0; i < 5; i++)
        {
            await ChangePasswordAsync(client, email, WrongPassword);
        }

        await ChangePasswordAsync(client, email, WebAppFixture.Password);

        Assert.True(await HasPasswordAsync(email, WebAppFixture.Password));
    }

    [Fact]
    public async Task Changing_the_password_logs_out_other_devices()
    {
        // Checks the login on every request, so the test does not have to wait for the real interval.
        await using var host = app.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero)));
        var (email, client) = await LoggedInAsync(host);
        var otherDevice = host.CreateClient(Https);
        await LoginAsync(otherDevice, email, WebAppFixture.Password);
        Assert.True(await IsLoggedInAsync(otherDevice));

        await ChangePasswordAsync(client, email, WebAppFixture.Password);

        Assert.False(await IsLoggedInAsync(otherDevice));
        Assert.True(await IsLoggedInAsync(client));
    }

    [Fact]
    public void Other_devices_are_logged_out_within_a_minute()
    {
        var options = app.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value;

        Assert.True(options.ValidationInterval <= TimeSpan.FromMinutes(1));
    }

    // ---------- Helpers ----------

    private const string ChangePasswordUrl = "/AccountSettings/ChangePassword";

    private async Task<(string Email, HttpClient Client)> LoggedInAsync(WebApplicationFactory<Program> host)
    {
        var email = await app.CreateAccountAsync();
        var client = host.CreateClient(Https);
        Assert.True((await LoginAsync(client, email, WebAppFixture.Password)).LoggedIn);
        return (email, client);
    }

    /// <summary>Opens a page that needs a login: OK when logged in, a redirect when not.</summary>
    private static async Task<bool> IsLoggedInAsync(HttpClient client)
    {
        using var response = await client.GetAsync(ChangePasswordUrl);
        return response.StatusCode == HttpStatusCode.OK;
    }

    private static Task<Page> ChangePasswordAsync(HttpClient client, string email, string current, string password = NewPassword) =>
        PostAsync(client, ChangePasswordUrl, email, new()
        {
            ["CurrentPassword"] = current, ["Password"] = password, ["ConfirmPassword"] = password,
        });

    private static WebApplicationFactoryClientOptions Https =>
        new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false };

    private async Task<Page> FailFiveTimesAsync(HttpClient client, string email)
    {
        var page = await LoginAsync(client, email, WrongPassword);
        for (var i = 1; i < 5; i++)
        {
            page = await LoginAsync(client, email, WrongPassword);
        }
        return page;
    }

    private async Task<string> RegisterAsync(string email) =>
        (await PostAsync(app.CreateClient(Https), "/Account/Register", email, new()
        {
            ["Email"] = email, ["Password"] = NewPassword, ["ConfirmPassword"] = NewPassword,
        })).Text;

    private static Task<Page> LoginAsync(HttpClient client, string email, string password) =>
        PostAsync(client, "/Account/Login", email, new() { ["Email"] = email, ["Password"] = password });

    private async Task<string> ResetAsync(string email, string code) =>
        (await PostAsync(app.CreateClient(Https), $"/Account/ResetPassword?code={code}", email, new()
        {
            ["Email"] = email, ["Code"] = code, ["Password"] = NewPassword, ["ConfirmPassword"] = NewPassword,
        })).Text;

    private Task<Page> PostEmailAsync(string url, string email) =>
        PostAsync(app.CreateClient(Https), url, email, new() { ["Email"] = email });

    /// <summary>Opens the verification link and submits the password form on it.</summary>
    private Task<Page> ChoosePasswordAsync(string email, Uri link, string password = NewPassword)
    {
        var query = QueryHelpers.ParseQuery(link.Query);
        return PostAsync(app.CreateClient(Https), link.PathAndQuery, email, new()
        {
            ["UserId"] = query["userId"].ToString(), ["Code"] = query["code"].ToString(),
            ["Password"] = password, ["ConfirmPassword"] = password,
        });
    }

    private static Uri LinkIn(IReadOnlyList<EmailMessage> emails) =>
        new(WebUtility.HtmlDecode(LinkPattern().Match(emails[^1].HtmlBody).Groups[1].Value));

    private Task<bool> IsConfirmedAsync(string email) =>
        app.WithUsersAsync(async users => (await users.FindByEmailAsync(email))!.EmailConfirmed);

    private Task<bool> HasPasswordAsync(string email, string password) =>
        app.WithUsersAsync(async users => await users.CheckPasswordAsync((await users.FindByEmailAsync(email))!, password));

    /// <summary>Opens the form, posts it, and returns the page without the parts that always differ.</summary>
    private static async Task<Page> PostAsync(HttpClient client, string url, string email, Dictionary<string, string> form)
    {
        var token = TokenPattern().Match(await client.GetStringAsync(url)).Groups[1].Value;
        form["__RequestVerificationToken"] = token;

        using var response = await client.PostAsync(url, new FormUrlEncodedContent(form));
        var html = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Redirect, $"{url}: {response.StatusCode}");

        var text = TokenPattern().Replace(html, "").Replace(email, "EMAIL");
        return new Page(response.StatusCode == HttpStatusCode.Redirect, text);
    }

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private sealed record Page(bool LoggedIn, string Text);

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex LinkPattern();
}
