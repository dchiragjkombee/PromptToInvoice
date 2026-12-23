using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Application.Profiles;
using PromptToInvoice.Web.Infrastructure;
using PromptToInvoice.Web.Models.Profile;

namespace PromptToInvoice.Web.Controllers;

/// <summary>The user's business profile (PROF-01..07).</summary>
[AllowWithoutProfile]
public sealed class ProfileController(IProfileService profiles, ICurrencyService currencies) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var profile = await profiles.GetAsync(cancellationToken);
        var model = profile is null ? new ProfileViewModel() : ProfileViewModel.From(profile);
        return await FormAsync(model, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Index(ProfileViewModel model, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(model.DefaultCurrency)
            && !(await currencies.ListAsync(cancellationToken)).Any(c => c.Code == model.DefaultCurrency))
        {
            ModelState.AddModelError(nameof(model.DefaultCurrency), "Choose a currency from the list.");
        }
        if (!string.IsNullOrEmpty(model.TimeZoneId) && !TimeZones.IsValid(model.TimeZoneId))
        {
            ModelState.AddModelError(nameof(model.TimeZoneId), "Choose a timezone from the list.");
        }

        var logo = await ReadLogoAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            return await FormAsync(model, cancellationToken);
        }

        var isNew = !await profiles.ExistsAsync(cancellationToken);
        await profiles.SaveAsync(profile =>
        {
            model.ApplyTo(profile);
            if (logo is not null || model.RemoveLogo)
            {
                profile.Logo = logo?.Content;
                profile.LogoContentType = logo?.ContentType;
            }
        }, cancellationToken);

        if (isNew)
        {
            return RedirectToAction("Index", "Home");
        }
        TempData["Saved"] = true;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Logo(CancellationToken cancellationToken)
    {
        var logo = await profiles.GetLogoAsync(cancellationToken);
        if (logo is null)
        {
            return NotFound();
        }

        // An SVG opened directly in the browser is a web page of its own, so it may not run or load anything.
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; img-src data:; style-src 'unsafe-inline'; sandbox";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(logo.Content, logo.ContentType);
    }

    private async Task<Logo?> ReadLogoAsync(ProfileViewModel model, CancellationToken cancellationToken)
    {
        if (model.LogoFile is not { } file)
        {
            return null;
        }
        if (file.Length > LogoFile.MaxBytes)
        {
            ModelState.AddModelError(nameof(model.LogoFile), LogoFile.TooLarge);
            return null;
        }

        using var content = new MemoryStream();
        await file.CopyToAsync(content, cancellationToken);
        var (logo, error) = LogoFile.Check(content.ToArray());
        if (error is not null)
        {
            ModelState.AddModelError(nameof(model.LogoFile), error);
        }
        return logo;
    }

    private async Task<IActionResult> FormAsync(ProfileViewModel model, CancellationToken cancellationToken)
    {
        ViewData["IsNew"] = !await profiles.ExistsAsync(cancellationToken);
        ViewData["HasLogo"] = await profiles.GetLogoAsync(cancellationToken) is not null;
        ViewData["Currencies"] = (await currencies.ListAsync(cancellationToken))
            .Select(c => new SelectListItem($"{c.Code} – {c.Name}", c.Code)).ToList();
        // The browser can know a timezone by another name than the list, so keep the chosen one in it.
        var chosen = TimeZones.IsValid(model.TimeZoneId) ? new[] { model.TimeZoneId } : [];
        ViewData["TimeZones"] = TimeZones.Ids.Union(chosen).Order(StringComparer.Ordinal)
            .Select(id => new SelectListItem(id.Replace('_', ' '), id)).ToList();
        return View(nameof(Index), model);
    }
}
