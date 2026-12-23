# PromptToInvoice — Database Design (MVP)

| | |
|---|---|
| Version | 1.0 |
| Date | 2026-12-14 |
| Database | Microsoft SQL Server (Azure SQL in production) |
| Access | EF Core with migrations; stored procedures for reports and heavy queries |
| Status | **Approved by the owner (2026-12-14).** |

Based on [Requirements.md](Requirements.md) v1.5 and the owner's answers of 2026-12-14.

---

## 1. Design rules

| Rule | Decision |
|---|---|
| Tenant isolation | Every user-data table has a `UserId` column (FK to `AspNetUsers.Id`). EF Core global query filters add `WHERE UserId = @currentUser` to every query (AUTH-05). `UserId` is also a concurrency token, so every UPDATE and DELETE checks it, and foreign keys between invoices, clients, line items, AI sessions and AI messages include it where listed below. In the MVP one user = one business profile, so `UserId` is the tenant key. |
| Timestamps | Moments in time (`CreatedAt`, `SentAt`, `PaidAt` …) are stored in **UTC** as `datetime2(0)` and shown in the user's timezone. Changing the timezone therefore never corrupts older records. |
| Calendar dates | Issue date, due date and the AI-usage day are `date` values in the **user's timezone** (the day the user sees). |
| Timezone | The profile stores an IANA timezone id (e.g. `Europe/Berlin`). |
| Money | `decimal(19,4)` everywhere. Line amounts are stored unrounded. Only the invoice totals (subtotal, discount, tax, total) are rounded — half away from zero — to the currency's ISO 4217 decimal places from the `Currencies` table. |
| Calculation order | Subtotal → discount → tax on the discounted amount → total (owner decision). An invoice uses **either** line discounts **or** one invoice discount, never both (validated in C#). |
| Calculations | Done in C# only (AI-05). Stored amounts are a snapshot of the C# result; the database never recalculates them. |
| Soft delete | Only Draft invoices can be deleted (INV-13). Delete sets `IsDeleted = 1`; a global query filter hides them. Nothing else is deleted in the MVP. |
| Snapshots | An invoice copies the seller and buyer details at the moment it becomes Sent, so a later profile/client change never alters a locked invoice (INV-06). |
| Enums | Stored as `tinyint`; the C# enum is the source of names. |
| Concurrency | `Invoices` has a `rowversion` column so two browser tabs cannot overwrite each other's edits. |
| Primary keys | `int IDENTITY`, except `AiMessages` (`bigint`) and the Identity tables (`nvarchar(450)` string ids). |
| Retention | Nothing is purged automatically in the MVP; AI history is kept permanently (owner decision). |

---

## 2. ER diagram

```mermaid
erDiagram
    AspNetUsers ||--|| BusinessProfiles : "has one"
    AspNetUsers ||--o{ Clients : owns
    AspNetUsers ||--o{ Invoices : owns
    AspNetUsers ||--o{ InvoiceNumberSequences : "numbers per year"
    AspNetUsers ||--o{ AiSessions : starts
    AspNetUsers ||--o{ AiUsage : "daily count"
    Clients ||--o{ Invoices : "billed to"
    Invoices ||--|{ InvoiceLineItems : contains
    AiSessions ||--o{ AiMessages : contains
    AiSessions |o--o| Invoices : "produced draft"
    Currencies ||--o{ Invoices : "priced in"
    Currencies ||--o{ Clients : "default"
    Currencies ||--o{ BusinessProfiles : "default"
```

---

## 3. Tables

### 3.1 Identity tables (ASP.NET Core Identity)

`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims` — created by Identity unchanged. Email confirmation (AUTH-02) and password reset (AUTH-04) use Identity's own token tables. No custom columns in the MVP.

### 3.2 `BusinessProfiles` (PROF-01..05)

| Column | Type | Null | Notes |
|---|---|---|---|
| Id | int identity | no | PK |
| UserId | nvarchar(450) | no | FK → AspNetUsers. **Unique** (one profile per user in MVP) |
| Name | nvarchar(200) | no | Business name |
| Address | nvarchar(500) | no | One multi-line text field (owner decision) |
| Email | nvarchar(256) | no | |
| Phone | nvarchar(50) | yes | |
| TaxNumber | nvarchar(50) | yes | Tax / VAT number |
| BankDetails | nvarchar(1000) | yes | Multi-line free text printed on the PDF |
| DefaultCurrency | char(3) | no | FK → Currencies.Code |
| DefaultPaymentTermsDays | int | no | e.g. 30 → due date = issue date + 30 |
| DefaultTermsText | nvarchar(1000) | yes | e.g. "Payment due within 30 days of the issue date." |
| TimeZoneId | nvarchar(64) | no | IANA id, e.g. `America/New_York` |
| PageSize | tinyint | no | 1 = A4, 2 = US Letter |
| DateFormat | tinyint | no | 1 = MM/dd/yyyy, 2 = dd/MM/yyyy, 3 = yyyy-MM-dd |
| AccentColor | char(7) | no | Hex, e.g. `#1F4E79` (TPL-02) |
| Logo | varbinary(max) | yes | PNG/JPG/SVG, max 1 MB (checked in C#) |
| LogoContentType | varchar(50) | yes | `image/png`, `image/jpeg`, `image/svg+xml` |
| CreatedAt | datetime2(0) | no | UTC |
| UpdatedAt | datetime2(0) | no | UTC |

### 3.3 `Clients` (CLI-01..05)

| Column | Type | Null | Notes |
|---|---|---|---|
| Id | int identity | no | PK |
| UserId | nvarchar(450) | no | FK → AspNetUsers |
| Name | nvarchar(200) | no | Collation `Latin1_General_100_CI_AS_SC` (CLI-06); `Invoices.BuyerName` has the same one |
| Email | nvarchar(256) | yes | Needed to email an invoice |
| Address | nvarchar(500) | yes | One multi-line text field |
| TaxId | nvarchar(50) | yes | |
| Currency | char(3) | yes | FK → Currencies.Code (CUR-03 step 2) |
| CreatedAt | datetime2(0) | no | UTC |
| UpdatedAt | datetime2(0) | no | UTC |

Indexes: `(UserId, Name)`, **unique** (CLI-06), also used for lookup when AI names a client (CLI-04).
Delete rule: FK from `Invoices.ClientId` is `ON DELETE NO ACTION`, and the app blocks deleting a client that has any invoice (CLI-05).

### 3.4 `Invoices` (INV-01..14)

| Column | Type | Null | Notes |
|---|---|---|---|
| Id | int identity | no | PK |
| UserId | nvarchar(450) | no | FK → AspNetUsers |
| ClientId | int | no | FK `(UserId, ClientId)` → Clients `(UserId, Id)`: only the same user's client |
| Status | tinyint | no | 1 Draft, 2 Sent, 3 Paid, 4 Overdue, 5 Cancelled |
| Source | tinyint | no | 1 AI, 2 Manual (INV-12) |
| AiSessionId | int | yes | FK → AiSessions, when created by AI |
| InvoiceNumber | varchar(20) | yes | `INV-YYYY-NNNN`; **null while Draft** (INV-03) |
| NumberYear | smallint | yes | Year of `IssueDate`, set when Sent |
| NumberSequence | int | yes | Set when Sent |
| IssueDate | date | no | Defaults to the user's local date when the Draft is created; editable while Draft |
| DueDate | date | no | Defaults to IssueDate + payment-terms days; editable while Draft |
| PoNumber | nvarchar(50) | yes | |
| Currency | char(3) | no | FK → Currencies.Code |
| TaxPercent | decimal(5,2) | yes | Invoice-level tax (TAX-01) |
| DiscountType | tinyint | yes | 1 Percent, 2 Amount. Set only when the invoice uses an invoice-level discount |
| DiscountValue | decimal(19,4) | yes | |
| Subtotal | decimal(19,4) | no | Rounded snapshot of the C# result |
| DiscountTotal | decimal(19,4) | no | Rounded |
| TaxTotal | decimal(19,4) | no | Rounded |
| Total | decimal(19,4) | no | Rounded |
| Terms | nvarchar(1000) | yes | |
| Notes | nvarchar(2000) | yes | |
| SellerName, SellerAddress, SellerEmail, SellerPhone, SellerTaxNumber, SellerBankDetails | as in profile | yes | Seller snapshot, filled when Sent |
| BuyerName, BuyerEmail, BuyerAddress, BuyerTaxId | as in client | yes | Buyer snapshot, filled when Sent |
| SentAt | datetime2(0) | yes | UTC |
| PaidAt | datetime2(0) | yes | UTC |
| CancelledAt | datetime2(0) | yes | UTC |
| IsDeleted | bit | no | Soft delete, Drafts only |
| DeletedAt | datetime2(0) | yes | UTC |
| CreatedAt | datetime2(0) | no | UTC |
| UpdatedAt | datetime2(0) | no | UTC |
| RowVersion | rowversion | no | Optimistic concurrency |

Indexes:
- Unique filtered: `(UserId, InvoiceNumber) WHERE InvoiceNumber IS NOT NULL`
- `(UserId, Status, DueDate)` — overdue job and dashboard
- `(UserId, ClientId)` — search by client
- `(UserId, Currency, IssueDate)` — dashboard per currency, monthly chart, search by date

### 3.5 `InvoiceLineItems`

| Column | Type | Null | Notes |
|---|---|---|---|
| Id | int identity | no | PK |
| UserId | nvarchar(450) | no | FK → AspNetUsers. Same as the parent row's (owner decision 2026-12-15) |
| InvoiceId | int | no | FK `(UserId, InvoiceId)` → Invoices `(UserId, Id)`, `ON DELETE CASCADE` |
| SortOrder | int | no | Display order |
| Description | nvarchar(500) | no | |
| Quantity | decimal(18,4) | no | |
| Rate | decimal(19,4) | no | |
| DiscountType | tinyint | yes | Per-line discount; only when the invoice has no invoice-level discount |
| DiscountValue | decimal(19,4) | yes | |
| TaxPercent | decimal(5,2) | yes | Per-line tax; null = use invoice `TaxPercent`. Always printed in the Tax column |
| Amount | decimal(19,4) | no | Unrounded snapshot of the C# result |

### 3.6 `InvoiceNumberSequences` (INV-02, INV-03)

| Column | Type | Null | Notes |
|---|---|---|---|
| UserId | nvarchar(450) | no | PK part 1 |
| Year | smallint | no | PK part 2 — year of the invoice's issue date |
| LastNumber | int | no | Last number given out |

The next number is taken inside the same transaction that marks the invoice Sent, with an update lock, so two invoices can never get the same number and there are no gaps.

### 3.7 `AiSessions` (AI-12)

| Column | Type | Null | Notes |
|---|---|---|---|
| Id | int identity | no | PK |
| UserId | nvarchar(450) | no | FK → AspNetUsers |
| Status | tinyint | no | 1 Open, 2 DraftCreated, 3 Abandoned, 4 Failed |
| Model | varchar(100) | no | The Claude model id used |
| StartedAt | datetime2(0) | no | UTC |
| EndedAt | datetime2(0) | yes | UTC |

### 3.8 `AiMessages` (AI-12)

| Column | Type | Null | Notes |
|---|---|---|---|
| Id | bigint identity | no | PK |
| UserId | nvarchar(450) | no | FK → AspNetUsers. Same as the parent row's (owner decision 2026-12-15) |
| AiSessionId | int | no | FK `(UserId, AiSessionId)` → AiSessions `(UserId, Id)`, `ON DELETE CASCADE` |
| Role | tinyint | no | 1 User, 2 Assistant |
| Content | nvarchar(max) | no | Prompt, follow-up question, answer, or extracted JSON |
| InputTokens | int | yes | From the API response, for cost tracking |
| OutputTokens | int | yes | |
| CreatedAt | datetime2(0) | no | UTC |

### 3.9 `AiUsage` (AI-07, AI-08, AI-11)

| Column | Type | Null | Notes |
|---|---|---|---|
| UserId | nvarchar(450) | no | PK part 1 |
| UsageDate | date | no | PK part 2 — the user's local date |
| RequestCount | int | no | Incremented atomically before each AI call; the call is refused at the limit |

### 3.10 `Currencies` (reference data, CUR-01, CUR-04)

| Column | Type | Null | Notes |
|---|---|---|---|
| Code | char(3) | no | PK, ISO 4217 (e.g. `USD`) |
| Name | nvarchar(100) | no | |
| MinorUnits | tinyint | no | Decimal places: 2, 0, 3 … |
| IsActive | bit | no | |

Seeded by an EF migration with the ISO 4217 list. Amounts are printed with the code (`USD 1,620.00`), so no symbol column is needed.

---

## 4. Stored procedures

| Procedure | Used by | What it does |
|---|---|---|
| `usp_Dashboard_GetSummary @UserId, @Today` | DASH-01 | Billed, paid, unpaid and overdue totals — **one row per currency** |
| `usp_Dashboard_GetMonthly @UserId, @Currency, @FromMonth, @ToMonth` | DASH-02 | Billed and paid totals per month for one currency (the chart has a currency selector) |
| `usp_Invoice_Search @UserId, @ClientId, @Status, @FromDate, @ToDate, @InvoiceNumber, @Page, @PageSize` | INV-11 | Filtered, paged invoice list with total row count. Joins only the same user's clients (v2) |
| `usp_Invoice_MarkOverdue @TimeZoneId, @LocalToday` | INV-09 | Sets Sent invoices with `DueDate < @LocalToday` to Overdue for users in that timezone. The background job calls it once per timezone in use, with that timezone's local date. |
| `usp_InvoiceNumber_Next @UserId, @Year` | INV-02/03 | Returns the next number under `UPDLOCK, HOLDLOCK`, creating the year row if needed. Refuses to run outside a transaction (v2) |

All other reads and writes (profile, clients, invoice editing, AI history) go through EF Core.

---

## 5. Owner decisions applied (2026-12-14)

| Question | Decision |
|---|---|
| Dashboard with several currencies | Totals per currency |
| Line discount and invoice discount together | Only one of the two per invoice |
| Year in the invoice number | Year of the issue date |
| Address | One text field |
| Payment terms | Number of days + text |
| Rounding | Only totals, half away from zero |
| Timestamps | UTC (calendar dates stay in the user's timezone) |
| AI history retention | Keep permanently |
| Issue date | Set when the Draft is created, editable while Draft |

No open questions remain. The owner approved this design on 2026-12-14.
