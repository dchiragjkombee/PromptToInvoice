# PromptToInvoice

AI invoicing SaaS: the user describes work in plain English and gets a ready-to-send invoice.
The owner's main goal is to learn AI-driven development, so the process matters as much as the product.

## Read first

- `docs/Requirements.md` — source of truth. Use its IDs (AUTH-05, INV-02, ...) in code comments and tests.
- `docs/Database-Design.md` — tables, indexes, stored procedures.
- `docs/Coding-Plan.md` — the 8 phases and their current status.
- `docs/mockups/invoice-mockup.html` — approved invoice PDF layout.

## Working with the owner

- Ask every open question first, and start work only after the owner confirms.
- Do not decide undocumented details yourself. If a choice was unavoidable, say so in your report.
- Start a phase only after the owner approves the previous one.
- Chat in Gujarati. Write code, comments and docs in English.
- Say plainly when the owner skips a step or picks a weak option, and explain the right way briefly.
- Report what was not tested as clearly as what was.

## Process for each phase

1. Plan: agree what will be built and what "done" means.
2. Build in small steps, with tests. For a bug, write a failing test first, then fix it.
3. Review in a new session: `/code-review` and `/security-review`.
4. The owner runs the app and tries it.
5. Update the phase status in `docs/Coding-Plan.md`, then commit. Commit or push only when the owner asks.
   After a push, check that the CI run on GitHub is green.

## Commands

```powershell
dotnet tool restore
dotnet build
dotnet test
dotnet run --project src/PromptToInvoice.Web --launch-profile https   # https://localhost:7260
dotnet tool run dotnet-ef migrations add <Name> --project src/PromptToInvoice.Infrastructure --startup-project src/PromptToInvoice.Web --output-dir Persistence/Migrations
dotnet tool run dotnet-ef database update --project src/PromptToInvoice.Infrastructure --startup-project src/PromptToInvoice.Web
```

- Stop the running app before building; it locks the DLLs.
- Tests need LocalDB. They create their own temporary databases and never use the development one.

## Stack

.NET 10 (pinned in `global.json`), ASP.NET Core MVC with Bootstrap and jQuery (no Blazor, no Razor Pages),
SQL Server with EF Core and stored procedures, ASP.NET Core Identity, MailKit, Serilog, xUnit.

Layers: `Domain` ← `Application` ← `Infrastructure` ← `Web`, with module folders inside each layer.

## Code rules

- Package versions go only in `Directory.Packages.props`. Warnings are errors.
- **Tenant isolation:** entities owned by a user implement `IUserOwned` and get a tenant filter in `AppDbContext`.
  Stored procedures bypass these filters, so anything called for a user must take the signed-in user's id as `@UserId`.
  The only exception is the background job `usp_Invoice_MarkOverdue`, which runs for all users.
- **Migrations:** never change one that has shipped. To change a stored procedure, add `usp_Name.v2.sql` and a new migration.
- **Money:** `decimal(19,4)`. C# calculates every amount, never the AI. Round only totals, half away from zero.
- **Dates:** timestamps are UTC. Issue and due dates are the user's local `DateOnly`.
- **Access:** every page needs login unless it is marked `[AllowAnonymous]`.
- **Account pages:** messages must not reveal whether an email has an account.

## Secrets

The GitHub repository is public. Keep SMTP details and API keys in `dotnet user-secrets`,
never in `appsettings.json`, code, docs or chat.
