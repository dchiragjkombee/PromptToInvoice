using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Web.Models.Account;

namespace PromptToInvoice.Web.Controllers;

/// <summary>Sign-up, email verification, login/logout and password reset (AUTH-01..06).</summary>
[AllowAnonymous]
public sealed class AccountController(
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager,
    IEmailSender emailSender,
    ILogger<AccountController> logger) : Controller
{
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

        bool sent;
        if (emailTaken)
        {
            // The page must not reveal that the account exists; only the owner of the address is told, by email.
            var existing = await userManager.FindByEmailAsync(model.Email);
            sent = existing is not null && (await userManager.IsEmailConfirmedAsync(existing)
                ? await TrySendAccountExistsEmailAsync(existing)
                : await TrySendConfirmationEmailAsync(existing));
        }
        else
        {
            logger.LogInformation("New account created");
            sent = await TrySendConfirmationEmailAsync(user);
        }

        return sent
            ? MessageView("Check your email",
                $"We sent an email to {model.Email}. Open the link in it to continue, then log in.")
            : MessageView("Email could not be sent",
                "We could not send the verification email. Please try \"Resend verification email\" on the login page later.",
                showLoginLink: true);
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code)
    {
        if (userId is null || code is null)
        {
            return RedirectToAction("Index", "Home");
        }

        var user = await userManager.FindByIdAsync(userId);
        var ok = user is not null
                 && (await userManager.ConfirmEmailAsync(user, Decode(code))).Succeeded;

        return ok
            ? MessageView("Email verified", "Thank you — your email is verified. You can log in now.", showLoginLink: true)
            : MessageView("Link not valid", "This verification link is not valid or has expired. Use \"Resend verification email\" on the login page.", showLoginLink: true);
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
            await TrySendConfirmationEmailAsync(user);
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

        // Repeated wrong passwords lock the account for a while (Identity defaults: 5 attempts, 5 minutes).
        var result = await signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return LocalRedirect(Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl! : Url.Action("Index", "Home")!);
        }

        if (result.IsNotAllowed && await IsUnverifiedUsersPasswordAsync(model))
        {
            ModelState.AddModelError(string.Empty, "Please verify your email before logging in.");
            ViewData["ShowResend"] = true;
        }
        else
        {
            // One message for unknown email, wrong password and locked account, so emails cannot be probed.
            ModelState.AddModelError(string.Empty,
                "Invalid email or password. After several failed attempts, login is paused for a few minutes.");
        }
        return View(model);
    }

    /// <summary>
    /// Identity answers "not allowed" for an unverified account before it checks the password or counts failures,
    /// so both are done here.
    /// </summary>
    private async Task<bool> IsUnverifiedUsersPasswordAsync(LoginViewModel model)
    {
        var user = await userManager.FindByNameAsync(model.Email);
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return false;
        }

        if (await userManager.CheckPasswordAsync(user, model.Password))
        {
            return true;
        }

        await userManager.AccessFailedAsync(user);
        return false;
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
            var link = Url.Action(nameof(ResetPassword), "Account", new { code }, Request.Scheme)!;
            await TrySendAsync(user.Email!, "Reset your PromptToInvoice password",
                $"<p>To choose a new password, <a href=\"{HtmlEncoder.Default.Encode(link)}\">click here</a>.</p>" +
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
        await userManager.SetLockoutEndDateAsync(user!, null);
        await userManager.ResetAccessFailedCountAsync(user!);

        return MessageView("Password changed", "Your password has been reset. You can log in now.", showLoginLink: true);
    }

    // ---------- Helpers ----------

    private async Task<bool> TrySendConfirmationEmailAsync(IdentityUser user)
    {
        var code = Encode(await userManager.GenerateEmailConfirmationTokenAsync(user));
        var link = Url.Action(nameof(ConfirmEmail), "Account", new { userId = user.Id, code }, Request.Scheme)!;
        return await TrySendAsync(user.Email!, "Verify your PromptToInvoice email",
            $"<p>Welcome to PromptToInvoice.</p><p>Please verify your email by <a href=\"{HtmlEncoder.Default.Encode(link)}\">clicking here</a>.</p>");
    }

    private Task<bool> TrySendAccountExistsEmailAsync(IdentityUser user)
    {
        var login = HtmlEncoder.Default.Encode(Url.Action(nameof(Login), "Account", null, Request.Scheme)!);
        var forgot = HtmlEncoder.Default.Encode(Url.Action(nameof(ForgotPassword), "Account", null, Request.Scheme)!);
        return TrySendAsync(user.Email!, "You already have a PromptToInvoice account",
            $"<p>Someone tried to sign up with this email, but it already has an account.</p>" +
            $"<p>You can <a href=\"{login}\">log in</a> or <a href=\"{forgot}\">reset your password</a>.</p>" +
            "<p>If this was not you, you can ignore this email.</p>");
    }

    private async Task<bool> TrySendAsync(string to, string subject, string html)
    {
        try
        {
            await emailSender.SendAsync(new EmailMessage(to, subject, html), HttpContext.RequestAborted);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sending email '{Subject}' failed", subject);
            return false;
        }
    }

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
