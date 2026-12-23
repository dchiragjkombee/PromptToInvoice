# PromptToInvoice — Coding Plan (MVP)

| | |
|---|---|
| Version | 1.0 |
| Date | 2026-12-14 |
| Based on | [Requirements.md](Requirements.md) v1.5, [Database-Design.md](Database-Design.md) v1.0, [invoice mockup](mockups/invoice-mockup.html) |
| Status | **Approved by the owner (2026-12-14).** Each phase still starts only after the owner's confirmation. |

---

## 1. Working rules

- Work goes phase by phase. After each phase: show the owner what was built, then **wait for the owner's confirmation** before starting the next phase.
- Any detail not covered by the three approved documents is asked first, never assumed.
- Every phase ends with a green build and passing tests.
- Secrets (Claude API key, SMTP password, connection strings with passwords) live in .NET user-secrets on the developer machine, never in the repository. The owner enters them; they are never pasted into chat.

---

## 2. Development machine (checked 2026-12-14)

| Item | Found | Needed action |
|---|---|---|
| .NET 10 SDK | 10.0.401 installed (8.0 and 11.0 SDKs are also installed) | A `global.json` pins the solution to the .NET 10 SDK so the 11.0 SDK is not picked by mistake |
| SQL Server | Default instance `MSSQLSERVER` is running; LocalDB `MSSQLLocalDB` also exists | Development on the owner's machine uses the default instance (owner decision, changed from LocalDB on 2026-12-15), set as `ConnectionStrings:Default` in user-secrets; `appsettings.json` and the tests use LocalDB |
| EF Core tools (`dotnet-ef`) | Not installed | Installed as a **local tool** inside the repo (`dotnet-tools.json` at the repo root), not globally |
| Git | Not installed at first | Installed with winget: Git 2.56.1 |

---

## 3. Solution structure

```
PromptToInvoice/
├─ global.json                       → pins .NET 10 SDK
├─ PromptToInvoice.sln
├─ Directory.Build.props             → shared settings (nullable, warnings as errors, .NET 10)
├─ Directory.Packages.props          → central NuGet package versions
├─ dotnet-tools.json                 → dotnet-ef local tool
├─ docs/                             → requirements, design, mockups, this plan
├─ src/
│  ├─ PromptToInvoice.Domain/        → entities, enums, invoice calculation rules, no dependencies
│  ├─ PromptToInvoice.Application/   → use cases (services), interfaces, DTOs, validation
│  ├─ PromptToInvoice.Infrastructure/→ EF Core DbContext, migrations, stored procedures,
│  │                                   Claude client, SMTP, QuestPDF, background jobs
│  └─ PromptToInvoice.Web/           → ASP.NET Core MVC: controllers, Razor views,
│                                      Bootstrap + jQuery, Identity (MVC account pages)
└─ tests/
   ├─ PromptToInvoice.Domain.Tests/        → xUnit: calculations, rounding, status rules
   ├─ PromptToInvoice.Application.Tests/   → xUnit: use cases with fakes
   ├─ PromptToInvoice.Infrastructure.Tests/→ xUnit: numbering, stored procedures (real SQL Server)
   └─ PromptToInvoice.Web.Tests/           → xUnit: account pages over HTTP (real app, captured emails)
```

**Modular monolith:** inside each layer the code is grouped by module folders — `Profiles`, `Clients`, `Invoices`, `Ai`, `Dashboard`, `Shared` — so a module's code stays together.

**Dependency direction:** Web → Application → Domain; Infrastructure → Application/Domain. Domain depends on nothing.

**Stored procedures:** kept as `.sql` files under `Infrastructure/Persistence/StoredProcedures/` and applied by EF Core migrations, so the database is always created from migrations alone.

---

## 4. Phases

| # | Phase | What is built | Requirements | Done when |
|---|---|---|---|---|
| 1 | Foundation | Solution and projects as in section 3, `global.json`, packages, Serilog, DbContext with all tables from Database-Design.md, first migration, Currencies seed, the 5 stored procedures, empty MVC layout (Bootstrap) | NFR-01, NFR-06, Database-Design.md | Database is created from migrations; app starts and shows an empty home page over HTTPS |
| 2 | Accounts | ASP.NET Core Identity: sign-up, email verification, login/logout, password reset, password change; tenant query filters; SMTP email sender | AUTH-01..07, NFR-02, NFR-09 | A user can sign up, verify, log in, and reset and change their password; one user cannot see another's data (tested) |
| 3 | Profile and clients | Business profile page (incl. logo upload, timezone, page size, date format, color, payment terms); client list, add, edit, view; client delete blocked when it has invoices | PROF-01..07, CLI-01..03, CLI-05..06 | Profile and clients can be managed; rules are tested |
| 4 | Invoices (manual) | Blank-form invoice create/edit, line items, discount rules, tax, calculation and rounding in Domain, statuses, Draft soft delete, numbering on Sent, mark Sent/Paid/Cancelled, overdue background job, search and filter | INV-01..14, TAX-01..04, CUR-01..05 | Full invoice lifecycle works without AI; calculation, rounding, numbering and status rules have unit tests |
| 5 | PDF and email | QuestPDF document matching the approved mockup (A4/Letter, date format, color, logo, DRAFT label); download; send by email with PDF attached → Sent | OUT-01..07, TPL-01..02, INV-07 | PDF matches the mockup; email sends through the configured SMTP server |
| 6 | AI generation | Claude Sonnet 5.5 via Microsoft.Extensions.AI; prompt page; structured extraction; follow-up questions; new-client confirmation; currency order; daily limit (10, user's timezone); AI history saved | AI-01..12, CLI-04, CUR-03 | A prompt produces a correct Draft; limit and history work; tested with a set of sample prompts |
| 7 | Dashboard | Totals per currency and monthly chart with currency selector, using the stored procedures | DASH-01..02 | Dashboard shows correct numbers for test data |
| 8 | Quality | CI was moved forward to Phase 2 (owner, 2026-12-15). Final responsive check on mobile width, README with setup steps | NFR-05, NFR-07, NFR-08 | CI still green; owner can run the app from the README |

Deployment to Azure is **not** part of this plan; domain and Azure subscription are asked before deployment (Requirements §11).

---

### Phase status

| Phase | Status |
|---|---|
| 1 Foundation | Approved by the owner 2026-12-14 |
| 2 Accounts | Built 2026-12-14 — MVC AccountController (owner's choice), MailKit SMTP; login security fixes 2026-12-15 (lockout, no account disclosure); code review 2026-12-15: 10 findings fixed (password chosen at verification, background email queue, `App:BaseUrl` for email links, encrypted SMTP required, stricter tenant isolation); security review 2026-12-15: no new findings, one older account disclosure at login fixed; password change (AUTH-07) added 2026-12-23; email checked with a local test mail server (smtp4dev), real email not yet checked; approved by the owner 2026-12-23 |
| 3 Profile and clients | Built 2026-12-23 on branch `phase-3-profile-and-clients`; checked in the browser; two code and security reviews 2026-12-23: 10 findings fixed (logo checks, client name collation, simultaneous edits and deletes, client name in the log), the last 3 fixes not reviewed in a separate session; 177 tests pass; not yet checked with real company logos, on Linux or on Azure SQL; approved by the owner 2026-12-23 |
| 4–8 | Not started |

## 5. What the owner sees after each phase

- A short summary of what was built and which requirement IDs are covered.
- How to run it locally, and what to click to try it.
- Test results.
- Any question that came up during the phase.

---

## 6. Owner answers before Phase 1 (2026-12-14)

| Question | Answer |
|---|---|
| Install Git and use a new GitHub repository? | Yes |
| SQL Server for development | LocalDB (`(localdb)\MSSQLLocalDB`); changed on 2026-12-15 to the default instance, set in user-secrets |
| Is this coding plan approved? | **Yes — approved** |
| Who installs Git? | Claude, with winget |
| GitHub repository | New **public** repository, created by the owner on github.com; the owner gives the URL |
