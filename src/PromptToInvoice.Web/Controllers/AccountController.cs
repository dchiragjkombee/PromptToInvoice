using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Web.Infrastructure;
using PromptToInvoice.Web.Models.Account;

namespace PromptToInvoice.Web.Controllers;

/// <summary>Sign-up, email verification, login/logout and password reset (AUTH-01..06).</summary>
[AllowAnonymous, AllowWithoutProfile]
public sealed class AccountController(
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager,
    IEmailQueue emailQueue,
    IOptions<AppOptions> appOptions,
    ILogger<AccountController> logger) : Controller
{
    /// <summary>Checked when there is no real hash to check. Made with the same (default) settings as real ones.</summary>
    private static readonly string DummyPasswordHash =
        new PasswordHasher<IdentityUser>().HashPassword(new IdentityUser(), Guid.NewGuid().ToString());

    // ---------- Sign-up (AUTH-01, AUTH-02) ----------

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new IdentityUser { UserName = model.Email, Email = model.Email };
        var result = await userManager.CreateAsync(user, model.Password);
        var emailTaken = result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                                                       or nameof(IdentityErrorDescriber.DuplicateUserName));
        if (!result.Succeeded && !emailTaken)
        {
            AddErrors(result);
            return View(model);
        }

        if (emailTaken)
        {
            // The page must not reveal that the account exists; only the owner of the address is told, by email.
            var existing = await userManager.FindByEmailAsync(model.Email);
            if (existing is not null && await userManager.IsEmailConfirmedAsync(existing))
            {
                SendAccountExistsEmail(existing);
            }
            else if (existing is not null)
            {
                await SendConfirmationEmailAsync(existing);
            }
        }
        else
        {
            logger.LogInformation("New account created");
            await SendConfirmationEmailAsync(user);
        }

        return MessageView("Check your email",
            $"We sent an email to {model.Email}. Open the link in it to continue. " +
            "If it does not arrive, use \"Resend verification email\" on the login page.");
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code)
    {
        if (userId is null || code is null)
        {
            return RedirectToAction("Index", "Home");
        }

        return await FindUserToConfirmAsync(userId, code) is null
            ? InvalidConfirmationLink()
            : View(new ConfirmEmailViewModel { UserId = userId, Code = code });
    }

    /// <summary>
    /// Verifies the email and sets a new password. The sign-up password is not kept: anyone could have signed up
    /// with this address, and they must not be able to log in once its real owner verifies it.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await FindUserToConfirmAsync(model.UserId, model.Code);
        if (user is null)
        {
            return InvalidConfirmationLink();
        }

        // Password first, so the old one never works on a verified account. This also ends the link's validity.
        var result = await userManager.ResetPasswordAsync(
            user, await userManager.GeneratePasswordResetTokenAsync(user), model.Password);
        if (result.Succeeded)
        {
            result = await userManager.ConfirmEmailAsync(user, await userManager.GenerateEmailConfirmationTokenAsync(user));
        }
        if (!result.Succeeded)
        {
            AddErrors(result);
            return View(model);
        }

        await EndLockoutAsync(user);
        return MessageView("Email verified", "Thank you — your email is verified. You can log in now.", showLoginLink: true);
    }

    [HttpGet]
    public IActionResult ResendConfirmation() => View(new EmailViewModel());

    [HttpPost]
    public async Task<IActionResult> ResendConfirmation(EmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && !await userManager.IsEmailConfirmedAsync(user))
        {
            await SendConfirmationEmailAsync(user);
        }

        // Same answer whether or not the account exists, so emails cannot be probed.
        return MessageView("Check your email",
            "If an unverified account exists for that address, a new verification link has been sent.", showLoginLink: true);
    }

    // ---------- Login / logout (AUTH-03) ----------

    [HttpGet]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // Identity checks no password for an unknown email, an unverified account or a locked one. Do the same slow
        // work here, so the response time does not show the difference.
        var account = await userManager.FindByNameAsync(model.Email);
        if (account is null || !await userManager.IsEmailConfirmedAsync(account) || await userManager.IsLockedOutAsync(account))
        {
            userManager.PasswordHasher.VerifyHashedPassword(account ?? new IdentityUser(), DummyPasswordHash, model.Password);
        }

        // Repeated wrong passwords lock the account for a while (Identity defaults: 5 attempts, 5 minutes).
        var result = await signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return LocalRedirect(Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl! : Url.Action("Index", "Home")!);
        }

        // One message for every failure, so emails cannot be probed. An unverified account must not get its own message:
        // anyone can sign up with an email and then log in, and the answer would show if that email was already taken.
        ModelState.AddModelError(string.Empty,
            "Invalid email or password, or the email is not verified yet. " +
            "After several failed attempts, login is paused for a few minutes.");
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    // ---------- Password reset (AUTH-04) ----------

    [HttpGet]
    public IActionResult ForgotPassword() => View(new EmailViewModel());

    [HttpPost]
    public async Task<IActionResult> ForgotPassword(EmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && await userManager.IsEmailConfirmedAsync(user))
        {
            var code = Encode(await userManager.GeneratePasswordResetTokenAsync(user));
            var link = EmailLink(nameof(ResetPassword), new { code });
            Send(user.Email!, "Reset your PromptToInvoice password",
                $"<p>To choose a new password, <a href=\"{link}\">click here</a>.</p>" +
                "<p>If you did not ask for this, you can ignore this email.</p>");
        }

        // Same answer whether or not the account exists, so emails cannot be probed.
        return MessageView("Check your email",
            "If an account exists for that address, we sent a link to reset the password.");
    }

    [HttpGet]
    public IActionResult ResetPassword(string? code)
    {
        if (code is null)
        {
            return RedirectToAction("Index", "Home");
        }
        return View(new ResetPasswordViewModel { Code = code });
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        var result = user is null
            ? IdentityResult.Failed(userManager.ErrorDescriber.InvalidToken()) // same answer as a bad link
            : await userManager.ResetPasswordAsync(user, Decode(model.Code), model.Password);
        if (!result.Succeeded)
        {
            AddErrors(result);
            return View(model);
        }

        // The user proved they own the email, so end any lockout from earlier wrong passwords.
        await EndLockoutAsync(user!);

        return MessageView("Password changed", "Your password has been reset. You can log in now.", showLoginLink: true);
    }

    // ---------- Helpers ----------

    /// <summary>The unverified user a verification link belongs to, or null when the link is not valid.</summary>
    private async Task<IdentityUser?> FindUserToConfirmAsync(string userId, string code)
    {
        var user = await userManager.FindByIdAsync(userId);
        return user is not null
               && !await userManager.IsEmailConfirmedAsync(user)
               && await userManager.VerifyUserTokenAsync(user, userManager.Options.Tokens.EmailConfirmationTokenProvider,
                   UserManager<IdentityUser>.ConfirmEmailTokenPurpose, Decode(code))
            ? user
            : null;
    }

    private ViewResult InvalidConfirmationLink() => MessageView("Link not valid",
        "This verification link is not valid or has expired. Use \"Resend verification email\" on the login page.", showLoginLink: true);

    private async Task EndLockoutAsync(IdentityUser user)
    {
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
    }

    private async Task SendConfirmationEmailAsync(IdentityUser user)
    {
        var code = Encode(await userManager.GenerateEmailConfirmationTokenAsync(user));
        var link = EmailLink(nameof(ConfirmEmail), new { userId = user.Id, code });
        Send(user.Email!, "Verify your PromptToInvoice email",
            $"<p>Welcome to PromptToInvoice.</p><p>To verify your email and choose your password, <a href=\"{link}\">click here</a>.</p>" +
            "<p>If you did not sign up, you can ignore this email.</p>");
    }

    private void SendAccountExistsEmail(IdentityUser user) =>
        Send(user.Email!, "You already have a PromptToInvoice account",
            "<p>Someone tried to sign up with this email, but it already has an account.</p>" +
            $"<p>You can <a href=\"{EmailLink(nameof(Login))}\">log in</a> or <a href=\"{EmailLink(nameof(ForgotPassword))}\">reset your password</a>.</p>" +
            "<p>If this was not you, you can ignore this email.</p>");

    /// <summary>Emails go through the queue: waiting for the mail server would show that the account exists.</summary>
    private void Send(string to, string subject, string html) => emailQueue.Enqueue(new EmailMessage(to, subject, html));

    /// <summary>An HTML-encoded link to an account page, on the configured address (see <see cref="AppOptions.BaseUrl"/>).</summary>
    private string EmailLink(string action, object? values = null) =>
        HtmlEncoder.Default.Encode(new Uri(new Uri(appOptions.Value.BaseUrl), Url.Action(action, "Account", values)!).AbsoluteUri);

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static string Decode(string code)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return string.Empty;
        }
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private ViewResult MessageView(string title, string message, bool showLoginLink = false) =>
        View("Message", new AccountMessageViewModel(title, message, showLoginLink));
}
