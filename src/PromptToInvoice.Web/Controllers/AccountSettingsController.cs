using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PromptToInvoice.Web.Models.Account;

namespace PromptToInvoice.Web.Controllers;

/// <summary>
/// Account pages for a logged-in user. They are not in <see cref="AccountController"/> because that one is
/// [AllowAnonymous], which would also open these pages to everyone.
/// </summary>
public sealed class AccountSettingsController(
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager) : Controller
{
    // ---------- Change password (AUTH-07) ----------

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        // Wrong current passwords count like wrong logins, so nobody can keep guessing at an unlocked computer.
        if (await userManager.IsLockedOutAsync(user))
        {
            ModelState.AddModelError(string.Empty, "Too many wrong passwords. Please try again in a few minutes.");
            return View(model);
        }

        // This also changes the security stamp, which logs out the user's other devices (see Program.cs).
        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.Password);
        if (!result.Succeeded)
        {
            await AddErrorsAsync(user, result);
            return View(model);
        }

        await userManager.ResetAccessFailedCountAsync(user);
        await signInManager.RefreshSignInAsync(user); // keeps this device logged in
        TempData["PasswordChanged"] = true;
        return RedirectToAction(nameof(ChangePassword));
    }

    private async Task AddErrorsAsync(IdentityUser user, IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            if (error.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
            {
                await userManager.AccessFailedAsync(user);
                ModelState.AddModelError(nameof(ChangePasswordViewModel.CurrentPassword), "The current password is not correct.");
            }
            else
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }
}
