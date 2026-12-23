using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Application.Clients;
using PromptToInvoice.Web.Models.Clients;

namespace PromptToInvoice.Web.Controllers;

/// <summary>The user's clients (CLI-01..03, CLI-05, CLI-06).</summary>
public sealed class ClientsController(IClientService clients, ICurrencyService currencies) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await clients.ListAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken) =>
        await clients.GetAsync(id, cancellationToken) is { } client ? View(client) : NotFound();

    [HttpGet]
    public Task<IActionResult> Create(CancellationToken cancellationToken) =>
        FormAsync(null, new ClientViewModel(), cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create(ClientViewModel model, CancellationToken cancellationToken) =>
        SaveAsync(null, model, cancellationToken);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await clients.GetAsync(id, cancellationToken) is { } client
            ? await FormAsync(id, ClientViewModel.From(client), cancellationToken)
            : NotFound();

    [HttpPost]
    public Task<IActionResult> Edit(int id, ClientViewModel model, CancellationToken cancellationToken) =>
        SaveAsync(id, model, cancellationToken);

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken) =>
        await clients.GetAsync(id, cancellationToken) is { } client ? View(client) : NotFound();

    [HttpPost, ActionName(nameof(Delete))]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        switch (await clients.DeleteAsync(id, cancellationToken))
        {
            case DeleteClientResult.NotFound:
                return NotFound();
            case DeleteClientResult.HasInvoices:
                ModelState.AddModelError(string.Empty, "This client has invoices, so it cannot be deleted.");
                return await Delete(id, cancellationToken);
            default:
                TempData["Message"] = "The client has been deleted.";
                return RedirectToAction(nameof(Index));
        }
    }

    private async Task<IActionResult> SaveAsync(int? id, ClientViewModel model, CancellationToken cancellationToken)
    {
        if (model.Currency is not null
            && !(await currencies.ListAsync(cancellationToken)).Any(c => c.Code == model.Currency))
        {
            ModelState.AddModelError(nameof(model.Currency), "Choose a currency from the list.");
        }
        if (!ModelState.IsValid)
        {
            return await FormAsync(id, model, cancellationToken);
        }

        var (result, savedId) = await clients.SaveAsync(id, model.ApplyTo, cancellationToken);
        switch (result)
        {
            case SaveClientResult.NotFound:
                return NotFound();
            case SaveClientResult.DuplicateName:
                ModelState.AddModelError(nameof(model.Name), "You already have a client with this name.");
                return await FormAsync(id, model, cancellationToken);
            default:
                TempData["Message"] = "The client has been saved.";
                return RedirectToAction(nameof(Details), new { id = savedId });
        }
    }

    private async Task<IActionResult> FormAsync(int? id, ClientViewModel model, CancellationToken cancellationToken)
    {
        ViewData["ClientId"] = id;
        ViewData["Currencies"] = (await currencies.ListAsync(cancellationToken))
            .Select(c => new SelectListItem($"{c.Code} – {c.Name}", c.Code)).ToList();
        return View("Form", model);
    }
}
