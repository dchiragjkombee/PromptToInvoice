# PromptToInvoice — MVP Requirements

| | |
|---|---|
| Version | 1.8 |
| Date | 2026-12-14 |
| Source | `PromptToInvoice-Project-Doc.docx` (Project Overview, October 2026) and the owner's decisions (2026-12-14) |
| Status | Approved by the owner |

> This document contains only decisions the owner has confirmed. Details that are still open are listed separately in section 11 and must be confirmed with the owner before development.

---

## 1. Product summary

PromptToInvoice is a cloud-based SaaS invoicing platform. The user describes their work in plain English. AI turns that description into a draft invoice, which the user reviews and confirms.

Example prompt: *"10 hours of consulting for Acme Corp at $120/hour, due in 30 days"*

**Target users:** freelancers, consultants and small businesses in the US and Europe.

## 2. MVP goals

- Validate the core idea — creating an invoice from a prompt — with real users.
- Measure AI accuracy.
- Decide on future features from user feedback.
- Show investors a working product.

The MVP has no subscription billing. All MVP users are free.

---

## 3. Technology stack

| Area | Decision |
|---|---|
| Framework | .NET 10 (ASP.NET Core) |
| UI | ASP.NET Core MVC (C#, Razor views), Bootstrap + jQuery. Web only, responsive (works in mobile browsers) |
| Architecture | Modular monolith with Clean Architecture layers (Domain / Application / Infrastructure / Web) |
| Database | Microsoft SQL Server; Azure SQL in production |
| Data access | Entity Framework Core (with migrations) for normal work; SQL Server stored procedures, called from EF Core, for reports and heavy queries (such as the dashboard) |
| Multi-tenancy | One database, with a TenantId/UserId column in every user-data table |
| Authentication | ASP.NET Core Identity (email + password), Identity's default password rules |
| AI | Anthropic Claude API, model Claude Sonnet 5.5, behind the Microsoft.Extensions.AI abstraction (provider can be swapped) |
| PDF | QuestPDF |
| Email | SMTP. Server, port and credentials come from configuration; no specific provider is hard-coded. |
| Background jobs | .NET Hosted Service |
| Logging | Serilog |
| Testing | xUnit |
| Hosting | Azure App Service + Azure SQL, EU region. Development happens on a local machine first. |
| Source control / CI-CD | GitHub + GitHub Actions |

> Note: .NET 10 is an LTS (Long Term Support) release, supported until November 2028. The owner first said .NET 11, then confirmed .NET 10 (2026-12-14).
>
> Check the exact pricing of Claude Sonnet 5.5 before development starts.

---

## 4. Languages

| Area | Language |
|---|---|
| Prompt input | English only |
| Invoice / PDF | English only |
| Application UI | English only |

---

## 5. Functional requirements

### 5.1 User account (AUTH)

| ID | Requirement |
|---|---|
| AUTH-01 | The user can sign up with email and password. |
| AUTH-02 | Email verification is required after sign-up. The user chooses the password again after opening the verification link; the sign-up password is not kept (owner decision 2026-12-15), so nobody can prepare an account with someone else's email. |
| AUTH-03 | The user can log in and log out with email and password. |
| AUTH-04 | The user can reset their password by email. |
| AUTH-05 | Each user can see and change only their own data (tenant isolation). |
| AUTH-06 | Password rules follow ASP.NET Core Identity defaults: at least 6 characters, with an uppercase letter, a lowercase letter, a digit and a special character. |
| AUTH-07 | A logged-in user can change their password by entering the current password and a new one (added by the owner 2026-12-15). Their other devices are then logged out. |

### 5.2 Business profile (PROF)

| ID | Requirement |
|---|---|
| PROF-01 | In the MVP each user has one business profile. |
| PROF-02 | Profile fields: business name, address, email, phone, logo, tax/VAT number, bank details, default currency, default payment terms (number of days + text), timezone, PDF page size (A4 or US Letter), date format (MM/dd/yyyy, dd/MM/yyyy or yyyy-MM-dd), brand color. |
| PROF-05 | The logo can be PNG, JPG or SVG, at most 1 MB, and is stored in the database. A PNG or JPG can have at most 25 megapixels (for example 5000 x 5000); pictures inside an SVG count together. An SVG can be nested at most 100 levels deep (limits: owner decision 2026-12-23). |
| PROF-03 | Profile details appear automatically as the seller on every new invoice. |
| PROF-04 | The user can edit the profile. |
| PROF-06 | The profile is required first: after login a user without a profile can open no other page until it is saved (owner decision 2026-12-23). Logging out and the account email links still work. |
| PROF-07 | A new profile form is pre-filled and the user can change it: timezone from the browser, currency USD, payment terms 30 days, A4, yyyy-MM-dd, brand color #1F4E79 (owner decision 2026-12-23). |

### 5.3 Clients (CLI)

| ID | Requirement |
|---|---|
| CLI-01 | The user can keep a list of clients. |
| CLI-02 | Client fields: name, email, address, tax ID, currency. |
| CLI-03 | The user can add, edit and view clients. |
| CLI-04 | If a prompt names a client that is not in the list, the system asks the user whether to create a new client. A client is never created without the user's approval. |
| CLI-05 | A client that has at least one invoice cannot be deleted or archived. |
| CLI-06 | A user cannot have two clients with the same name; upper and lower case count as the same (owner decision 2026-12-23). |

### 5.4 AI invoice generation (AI)

| ID | Requirement |
|---|---|
| AI-01 | The user writes a description of the work (prompt) in English. |
| AI-02 | AI extracts structured data from the prompt: client, line items (description, quantity, rate), discount, tax %, currency, due date / payment terms, PO number, notes. |
| AI-03 | If the prompt is incomplete, AI asks the user for the missing information. |
| AI-04 | AI output is always created as a **Draft** invoice. The invoice does not move forward until the user reviews and confirms it. |
| AI-05 | AI only extracts data. All calculations — amount, subtotal, discount, tax and total — are done in C# code. |
| AI-06 | Invoice text is in English. |
| AI-07 | Each user has a limit of 10 AI requests per day. The number can be changed in configuration. |
| AI-08 | Answers to AI follow-up questions also count as AI requests. |
| AI-09 | When the limit is reached, the user sees a clear message. |
| AI-10 | AI provider code sits behind an abstraction, so switching provider only needs a configuration and adapter change. |
| AI-11 | The AI limit's "day" follows the user's timezone (PROF-02). The limit resets at the user's midnight. |
| AI-12 | Prompts, AI follow-up questions, the user's answers and the extracted data are saved in the database permanently, to measure AI accuracy. |

### 5.5 Invoice (INV)

| ID | Requirement |
|---|---|
| INV-01 | Invoice fields: invoice number, issue date, due date, seller, buyer, PO number, line items (description, quantity, rate, amount), discount, subtotal, tax, total, currency, terms, notes. |
| INV-02 | Invoice number format is `INV-YYYY-NNNN` (e.g. `INV-2026-0001`). The sequence restarts at 0001 each year. `YYYY` is the year of the invoice's issue date. Each user has a separate sequence. |
| INV-03 | A Draft invoice has no number. The next number is assigned only when the invoice becomes Sent, so the numbering has no gaps. |
| INV-04 | Statuses: **Draft → Sent → Paid / Overdue / Cancelled**. |
| INV-05 | A Draft invoice can be fully edited. |
| INV-06 | After it is Sent, the invoice is locked and cannot be edited. To change it, the user cancels it and creates a new invoice. |
| INV-07 | When an email is sent successfully from the app, the invoice becomes Sent automatically. If the user downloads the PDF and sends it another way, they can mark it Sent manually. |
| INV-08 | The user can mark an invoice as Paid or Cancelled. |
| INV-09 | When the due date has passed and the invoice is not Paid, a background job marks it Overdue automatically. "Passed" is judged in the user's timezone. |
| INV-10 | A discount can be applied per line or to the whole invoice, as a % or a fixed amount. One invoice uses either line discounts or one invoice discount, never both. |
| INV-11 | The invoice list can be searched and filtered by client, status, date and invoice number. |
| INV-12 | The user can create an invoice manually from a blank form, without AI. This also works after the AI limit is reached. |
| INV-13 | Only Draft invoices can be deleted. Sent, Paid, Overdue or Cancelled invoices cannot be deleted. Deleting a Draft is a soft delete: it is hidden but stays in the database. |
| INV-14 | The issue date defaults to the user's local date when the Draft is created (or the date in the prompt) and can be edited while the invoice is a Draft. The due date defaults to issue date + payment-terms days. |

### 5.6 Tax (TAX)

| ID | Requirement |
|---|---|
| TAX-01 | The user enters the tax % manually, for the whole invoice or per line. |
| TAX-02 | The MVP has no automatic country-based tax rates. |
| TAX-03 | Calculation order: subtotal → discount → tax on the discounted amount → total. |
| TAX-04 | Only the totals (subtotal, discount, tax, total) are rounded, half away from zero, to the currency's decimal places. Line amounts are not rounded in storage. |

### 5.7 Currency (CUR)

| ID | Requirement |
|---|---|
| CUR-01 | Any ISO 4217 currency can be selected. |
| CUR-02 | One invoice has one currency. There is no exchange-rate conversion. |
| CUR-03 | A new invoice's currency is chosen in this order: (1) the currency written in the prompt, (2) otherwise the client's currency, (3) otherwise the business profile's default currency. The user can change it while the invoice is a Draft. |
| CUR-04 | Amounts are shown with the currency's own ISO 4217 decimal places (e.g. 2 for USD/EUR, 0 for JPY, 3 for BHD). |
| CUR-05 | Amounts are written with the currency code, e.g. `USD 1,620.00`. |

### 5.8 PDF and email (OUT)

| ID | Requirement |
|---|---|
| OUT-01 | Every invoice's PDF is generated with QuestPDF. |
| OUT-02 | The user can download the PDF. |
| OUT-03 | The user can email the invoice directly to the client from the app (PDF attached, via SMTP). |
| OUT-04 | The PDF layout is shown to the owner as a mockup before development and is used only after the owner confirms it. Mockup: `docs/mockups/invoice-mockup.html`. |
| OUT-05 | The PDF uses the page size and date format from the business profile. |
| OUT-06 | A Draft invoice's PDF can be downloaded. It has no watermark; the invoice number field shows "DRAFT". |
| OUT-07 | The PDF has an "Amount due" box at the top right, and the line-items table always shows a Tax column. |

### 5.9 Template and branding (TPL)

| ID | Requirement |
|---|---|
| TPL-01 | The MVP has one invoice template. |
| TPL-02 | The user can set their own logo and colors on the template. |

### 5.10 Dashboard (DASH)

| ID | Requirement |
|---|---|
| DASH-01 | The dashboard shows total billed, paid, unpaid and overdue amounts, separately for each currency. |
| DASH-02 | The dashboard shows a monthly billing chart for one currency at a time, chosen with a currency selector. |

---

## 6. Non-functional requirements

| ID | Requirement |
|---|---|
| NFR-01 | The whole application runs over HTTPS only. |
| NFR-02 | Passwords are stored with ASP.NET Core Identity hashing. |
| NFR-03 | Encryption at rest (Azure SQL TDE) is enabled on the database. |
| NFR-04 | Data stays in an Azure EU region. |
| NFR-05 | The UI works in both desktop and mobile browsers (responsive). |
| NFR-06 | Logging uses Serilog. |
| NFR-07 | Business logic — especially calculations and invoice numbering — has xUnit tests. |
| NFR-08 | GitHub Actions runs build and tests automatically. |
| NFR-09 | Secrets such as API keys and the SMTP password are never stored in code. |
| NFR-10 | Timestamps are stored in UTC and shown in the user's timezone. Calendar dates (issue date, due date, AI-usage day) are stored as the user's local date. |

---

## 7. Not in the MVP (later phases)

- Subscription billing and plans (Starter / Professional / Business / Enterprise), and plan limits
- More than one business profile
- Team seats, roles and permissions
- Two-factor authentication (2FA)
- Voice input
- Credit notes
- Partial payments and a Partially Paid status
- Duplicate invoice
- EU reverse-charge VAT
- Automatic country-based tax and tax APIs
- Exchange rates and multi-currency invoices
- More than one template
- Public invoice link
- Audit log
- GDPR data export and account deletion
- Google / Microsoft login
- Other languages for the UI and invoices (localization)
- Mobile app
- Payment reminders, cash-flow insights, predictive reporting
- Payment / banking / accounting integrations, and API access

---

## 8. Main user flow

1. The user signs up and verifies their email.
2. The user fills in the business profile.
3. The user writes a prompt, or creates an invoice manually from a blank form.
4. If needed, AI asks for missing information.
5. If the client is not in the list, the system asks whether to create a new client.
6. A Draft invoice is created (without a number), and C# does all calculations.
7. The user reviews, edits and confirms the draft. If it is not needed, they can delete the Draft.
8. The user emails it to the client, which marks the invoice Sent automatically — or downloads the PDF and marks it Sent manually. On becoming Sent, the invoice gets its number and is locked.
9. The user marks it Paid when payment arrives. If the due date passes, the system marks it Overdue.
10. The dashboard shows the current status.

---

## 9. Main data entities

- User (Identity)
- BusinessProfile
- Client
- Invoice
- InvoiceLineItem
- InvoiceNumberSequence (proposal: stores the next number per user and year)
- AiUsage (counts AI requests per day)

> The detailed database design is proposed in [Database-Design.md](Database-Design.md) and must be approved by the owner before development starts.

---

## 10. Risks and notes

| Area | Note |
|---|---|
| AI limit | Follow-up questions for missing information also count as requests, so one invoice from an incomplete prompt can use 2–3 requests. |
| SMTP | Gmail and Outlook SMTP have daily sending limits. The email service may need to change as the user base grows. |
| QuestPDF | The Community license is free only for small companies. Check the license terms before production. |
| GDPR | Account deletion and data export are not in the MVP. They may become legally required for EU users. |
| No credit notes | Correcting a Sent invoice means cancelling it and creating a new one. Some EU countries may legally require a credit note for this. |

---

## 11. Still to be decided (confirm with the owner before development)

1. Domain name and Azure subscription. Ask again before deployment.

The invoice PDF mockup (`docs/mockups/invoice-mockup.html`) and the database design (`docs/Database-Design.md`) were approved by the owner on 2026-12-14.
