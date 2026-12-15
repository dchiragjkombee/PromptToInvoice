using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

namespace PromptToInvoice.Web.Tests;

/// <summary>The account pages must not reveal who has an account, and must slow down password guessing.</summary>
public sealed partial class AccountSecurityTests(WebAppFixture app) : IClassFixture<WebAppFixture>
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
        Assert.Single(app.Emails.SentTo(unknown));
        Assert.Single(app.Emails.SentTo(existing));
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

    [Fact]
    public async Task Unverified_user_with_the_right_password_is_told_to_verify()
    {
        var email = await app.CreateAccountAsync(confirmed: false);

        var page = await LoginAsync(app.CreateClient(Https), email, WebAppFixture.Password);

        Assert.Contains("Please verify your email", page.Text);
    }

    [Fact]
    public async Task Reset_with_a_bad_link_answers_the_same_for_unknown_and_existing_email()
    {
        var existing = await app.CreateAccountAsync();
        var code = Encode("not-a-real-token");

        Assert.Equal(await ResetAsync(WebAppFixture.NewEmail(), code), await ResetAsync(existing, code));
    }

    // ---------- Password guessing ----------

    [Fact]
    public async Task Right_password_logs_in()
    {
        var email = await app.CreateAccountAsync();

        Assert.True((await LoginAsync(app.CreateClient(Https), email, WebAppFixture.Password)).LoggedIn);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Five_wrong_passwords_lock_the_account(bool confirmed)
    {
        var email = await app.CreateAccountAsync(confirmed);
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

    // ---------- Helpers ----------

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
}
