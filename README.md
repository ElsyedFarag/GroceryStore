# Grocery Store Management System — Build Progress

This is a large, multi-layer solution, built incrementally across several passes.
This package is now **feature-complete across all 7 steps**: Solution Structure + Domain + Database/EF Core
+ Application + Infrastructure + **MVC Web UI**.

## What's included

```
GroceryStore.sln
GroceryStore.Domain/          <- COMPLETE
  Common/
    BaseEntity.cs              (BaseEntity, BaseAuditableEntity)
    DomainException.cs         (DomainException, EntityInUseException)
  Enums/
    Enums.cs                   (PaymentMethod, InvoiceStatus, InventoryTransactionType,
                                 CashTransactionType, CashTransactionSource,
                                 ExpenseCategoryType, NotificationType)
  Entities/
    Category.cs, UnitOfMeasure.cs, Product.cs
    Supplier.cs, Customer.cs
    PurchaseInvoice.cs (+ PurchaseInvoiceItem), PurchaseReturn.cs (+ Item)
    SalesInvoice.cs (+ SalesInvoiceItem), SalesReturn.cs (+ Item)
    InventoryTransaction.cs, InventoryCount.cs (+ Item)
    CashBox.cs (+ CashTransaction)
    Expense.cs, Payments.cs (Supplier/Customer payments)
    Notification.cs
  Interfaces/
    IGenericRepository.cs
    IUnitOfWork.cs

GroceryStore.Persistence/      <- COMPLETE (database layer)
  Identity/
    ApplicationUser.cs         (ApplicationUser : IdentityUser, Roles, Permissions constants)
  Configurations/               (one IEntityTypeConfiguration<T> per entity)
    CatalogConfigurations.cs   (Category, UnitOfMeasure — unique name indexes)
    ProductConfiguration.cs    (unique barcode index, decimal precision, restrict-delete FKs)
    PartyConfigurations.cs     (Supplier, Customer)
    PurchaseConfigurations.cs (PurchaseInvoice/Item, PurchaseReturn/Item)
    SalesConfigurations.cs    (SalesInvoice/Item, SalesReturn/Item)
    InventoryConfigurations.cs (InventoryTransaction ledger, InventoryCount/Item)
    FinanceConfigurations.cs  (CashBox, CashTransaction, Expense, Supplier/CustomerPayment)
    NotificationConfiguration.cs
  Repositories/
    GenericRepository.cs        (implements IGenericRepository<T>)
    UnitOfWork.cs                (implements IUnitOfWork, manages DB transactions)
  Seed/
    GroceryStoreDbContextSeeder.cs  (seeds 3 roles + a default Admin user)
  GroceryStoreDbContext.cs      (extends IdentityDbContext<ApplicationUser>, auto audit stamping
                                  + soft-delete interceptor via SaveChanges override)
  GroceryStoreDbContextFactory.cs (design-time factory for `dotnet ef migrations add`)
  DependencyInjection.cs        (AddPersistence() extension: DbContext + Identity + UnitOfWork DI)

GroceryStore.Application/      <- COMPLETE (business logic layer)
  Common/
    Result.cs                   (Result / Result<T> — expected-failure pattern, no exceptions for business rules)
    PagedResult.cs               (PagedRequest, PagedResult<T>)
  DTOs/                          (one file per module: Catalog, Product, Party, Purchase, Sales,
                                   Inventory, Finance, Report — Create/Update/Dto records for every entity)
  Mappings/
    MappingProfile.cs            (AutoMapper: entity -> DTO for every module)
  Validators/                    (FluentValidation: one file per module, field-level + the stated
                                   business rules, e.g. SellingPrice >= PurchasePrice)
  Interfaces/                    (service contracts: ICategoryService, IProductService, ISupplierService,
                                   ICustomerService, IPurchaseInvoiceService, IPurchaseReturnService,
                                   ISalesInvoiceService, ISalesReturnService, IInventoryService,
                                   ICashBoxService, IExpenseService, IReportService, INotificationService)
  Services/                      (implementations of all interfaces above, built on IUnitOfWork)
  DependencyInjection.cs         (AddApplication() extension: AutoMapper + validators + all services)

GroceryStore.Infrastructure/   <- COMPLETE (cross-cutting concerns)
  Logging/
    SerilogConfiguration.cs      (console + rolling daily file + SQL Server sinks)
  FileStorage/
    LocalFileStorageService.cs   (implements IFileStorageService — saves product images to wwwroot/uploads)
  Backup/
    SqlServerBackupService.cs    (implements IDatabaseBackupService — native BACKUP/RESTORE DATABASE)
  BackgroundJobs/
    NotificationGenerationJob.cs (hosted service, scans every 30 min for low stock / outstanding balances)
  DependencyInjection.cs         (AddInfrastructure() extension)

GroceryStore.Web/              <- COMPLETE (MVC UI)
  Program.cs                     (wires up every layer, Identity cookie config, permission policies,
                                   Arabic RTL localization, auto-migrate + seed on startup)
  Authorization/                 (PermissionRequirement, PermissionAuthorizationHandler, RolePermissions
                                   — a static Role→Permission map backing policy-based [Authorize])
  Controllers/                   (Account, Home/Dashboard, Categories, Units, Products, Suppliers,
                                   Customers, Purchases, PurchaseReturns, POS, Sales, SalesReturns,
                                   Inventory, CashBox, Expenses, Reports, Users — one per module)
  Views/                         (matching Razor views: Bootstrap 5 RTL, DataTables listings, SweetAlert2
                                   confirmations; POS/Index.cshtml is the full point-of-sale screen —
                                   live product search, cart, customer picker, checkout via fetch();
                                   POS/Receipt.cshtml is a print-ready 80mm-style receipt)
  wwwroot/                       (site.css, site.js — confirmDelete/initDataTable/toast helpers)
```

## Persistence layer notes

- **Soft delete everywhere**: `BaseAuditableEntity.IsDeleted` + a global `HasQueryFilter` per entity
  means normal queries never see deleted rows, but the `DbContext.SaveChanges` override converts any
  `Remove()` call into `IsDeleted = true` automatically — no repository code needs to know about this.
- **Unique indexes enforce your stated business rules at the DB level** (not just in validators):
  Category.Name, UnitOfMeasure.Name, Product.Barcode, all invoice/return numbers. These are filtered
  (`WHERE IsDeleted = 0`) so a deleted category doesn't block reusing its name.
- **Restrict-delete on all "master data" foreign keys** (Category, Unit, Supplier, Customer, Product)
  — this is what enforces "prevent deletion if product has transactions" at the database level; SQL
  Server will throw if you try to delete a Product that's referenced by an invoice item, and the
  Application layer will catch that and surface a friendly message.
- **Money vs. quantity precision**: `decimal(18,2)` for all currency fields, `decimal(18,3)` for
  quantities/stock (so fractional units like 0.5 kg work correctly).
- **Migrations**: I can't run `dotnet ef` in this sandbox (no .NET SDK / network access to install it),
  so no `Migrations/` folder is generated yet. Once you open this in Visual Studio/Rider/CLI with the
  .NET 10 SDK, run:
  ```
  dotnet ef migrations add InitialCreate -p GroceryStore.Persistence -s GroceryStore.Web
  dotnet ef database update -p GroceryStore.Persistence -s GroceryStore.Web
  ```
  (this requires GroceryStore.Web to at least build and reference Persistence — see step 5 below).

## Design notes

- **Zero dependencies in Domain** — no EF Core, no Identity references, per Clean Architecture's
  dependency rule (Domain is the innermost circle).
- `UnitOfMeasure` is used instead of `Unit` to avoid a naming collision with the Unit of Work pattern.
- `ApplicationUser` (ASP.NET Core Identity) will live in **Infrastructure**, not Domain, since Identity
  requires a dependency on `Microsoft.AspNetCore.Identity`. Domain entities that need a user reference
  (e.g. `SalesInvoice.CashierId`) hold it as a plain `string` (the Identity user's Id) to keep Domain clean.
- `InventoryTransaction` is treated as an **immutable ledger** — every stock movement (purchase, sale,
  returns, adjustment) writes a row here, and `Product.CurrentStock` is a cached/derived value kept in
  sync by the Application layer's command handlers. This gives you a full audit trail and lets you
  reconcile stock at any time.
- Money fields use `decimal`, matching SQL Server's `decimal(18,2)` — this will be set explicitly in
  EF Core's Fluent configurations (next step) rather than relying on conventions.

## Application layer notes — the workflows that matter most

- **Purchases are a two-step workflow**: `CreateAsync` saves a `Draft` invoice (freely editable, nothing
  touches stock/balances yet). `ApproveAsync` is the actual workflow from the spec — inside one DB
  transaction it increases stock, writes an `InventoryTransaction` per line, adds the unpaid remainder to
  the supplier's balance, and posts a `CashTransaction` for whatever was paid immediately. If anything
  fails, the whole approval rolls back.
- **Sales complete atomically in a single call** (`SalesInvoiceService.CheckoutAsync`) since a cashier is
  standing at the register — there's no draft step. It re-prices every line server-side from the current
  `Product.SellingPrice` (never trusts a client-sent price), checks stock availability up front before
  writing anything, and requires walk-in (no customer selected) sales to be paid in full — credit/partial
  payment requires picking a customer, matching the spec's customer-balance workflow.
- **Purchase/Sales Returns** validate the returned quantity against what was actually purchased/sold on
  the original invoice (can't return more than you bought), restore/reduce stock with a ledger entry, and
  adjust the supplier/customer balance. Sales returns additionally split the refund between reducing the
  customer's debt first and cash-refunding any excess.
- **Inventory Counts** are a two-phase flow: `StartCountAsync` snapshots current system quantities,
  `SubmitCountedQuantitiesAsync` records what was physically counted (repeatable, until reconciled),
  and `ReconcileCountAsync` posts one `Adjustment` transaction per product with a non-zero difference —
  mirroring "Inventory Count" + "Inventory Reconciliation" as two distinct steps.
- **Everything server-side, nothing trusted from the client**: prices, totals, and stock checks are all
  recomputed/validated in the service layer regardless of what the DTO claims.
- **Not yet wired to real users**: services take a plain `string? userId` parameter for audit trails
  (`CreatedBy` on ledger entries) rather than depending on `ApplicationUser` directly, since Application
  must not reference Persistence/Identity. The Web layer will pass `User.FindFirstValue(ClaimTypes.NameIdentifier)`.
- I still can't run a real compiler in this sandbox — no .NET SDK available — so this hasn't been
  build-verified. I've been careful with types and using statements, but do a `dotnet build` as your
  first step once you open it locally, and let me know if anything doesn't compile so I can fix it.

## Infrastructure layer notes

- **IFileStorageService's contract lives in Application** (`Application/Interfaces/IFileStorageService.cs`),
  implemented here as `LocalFileStorageService` — saves under `wwwroot/uploads/{subFolder}/` with a
  GUID filename and an extension whitelist (jpg/jpeg/png/gif/webp). Swappable for cloud storage later
  without touching any calling code, since Web/Application only ever see the interface.
- **Backup/restore uses SQL Server's native T-SQL** (`BACKUP DATABASE` / `RESTORE DATABASE`), not a
  custom export format — this is simpler and more reliable than reinventing binary export/import, but
  note the backup file path must be reachable by the **SQL Server service account**, which is only
  guaranteed to be the same machine as the web app in a single-server deployment. `Restore` switches
  the DB to `SINGLE_USER` first since SQL Server won't restore over an in-use database.
- **Serilog writes to three sinks**: console (dev), a rolling daily file under `Logs/`, and a
  `Warning`+ SQL Server table (`ApplicationLogs`, auto-created) so errors are queryable from within
  the app later without grepping log files.
- **NotificationGenerationJob** is a `BackgroundService` (not a full job scheduler like Hangfire/Quartz —
  didn't want to add a dependency the spec didn't ask for) that re-scans every 30 minutes. Since
  `INotificationService.GenerateNotificationsAsync()` already dedupes against existing unread
  notifications, running it more often than needed is harmless.
- Infrastructure depends on Domain, Application, **and Persistence** (needs the connection string and,
  indirectly, `GroceryStoreDbContext`'s database name for the backup service) — this is the one layer
  that's allowed to see everything below it.

## Web layer notes

- **Permissions, not just roles**: `[Authorize(Policy = Permissions.ProductsManagement)]` etc. on every
  controller, backed by `RolePermissions` (a static Role→Permission table) and a custom
  `PermissionAuthorizationHandler`. Admin gets everything; Cashier gets Sales+Reports; StoreKeeper gets
  everything except Sales/Users — matching the spec's permission list without a full DB-editable ACL
  system (that's the seam to extend if you need per-user overrides later).
- **The POS screen is the centerpiece**: `Views/POS/Index.cshtml` is a single-page cart experience —
  type-ahead product search (also barcode-scanner-friendly, since a scanner just types+Enters into the
  same box), live cart totals, a customer picker for credit/partial sales, and a `fetch()` checkout that
  calls `SalesInvoiceService.CheckoutAsync` and opens a print-ready receipt in a new tab. Checkout posts
  JSON, so `Program.cs` reconfigures antiforgery to accept the token via header instead of a form field.
- **Purchases are Draft → Approve**, matching the Application layer's workflow: `Create` saves a draft,
  and a separate "اعتماد الفاتورة" (Approve) button on the details page triggers the actual stock/balance/
  cash transaction. Purchase/Sales Returns are created from an approved/completed invoice's details page.
- **Arabic RTL throughout** (`<html lang="ar" dir="rtl">`, Bootstrap's RTL build, Arabic labels/messages)
  since the spec calls for Arabic RTL support; the localization middleware is wired up if you want to add
  an English toggle later.
- **DataTables + SweetAlert2** are wired via small shared JS helpers (`initDataTable`, `confirmDelete`,
  `toast`) rather than repeating boilerplate on every page.
- I still can't compile or run this in the sandbox (no .NET SDK), so treat this as thoroughly-reasoned-
  through but not machine-verified. Likely first-build issues to watch for: NuGet package version pins
  (I used plausible-for-.NET-10 versions but should be checked against what's actually on nuget.org when
  you restore), and any namespace typo I couldn't catch without a compiler.

## Getting started once you have the .NET 10 SDK

```
cd GroceryStore
dotnet restore
dotnet ef migrations add InitialCreate -p GroceryStore.Persistence -s GroceryStore.Web
dotnet run --project GroceryStore.Web
```

Update `GroceryStore.Web/appsettings.json`'s connection string for your SQL Server instance first.
On first run, `Program.cs` auto-applies migrations and seeds the three roles plus a default Admin login:
**admin@grocerystore.local / Admin@12345** (change this immediately in a real deployment).

## What's deliberately left as follow-up work

- **Build verification**: this environment has no .NET SDK and no access to nuget.org, so nothing here
  has actually been compiled. Run `dotnet restore && dotnet build` first and expect to fix a handful of
  small issues (missing usings, minor signature mismatches) — the codebase was written and reviewed
  carefully, but a from-scratch static read can't catch everything a real compiler does.
- **PDF export Arabic font**: `ReportExportService` renders PDFs with "Tahoma" (bundled with Windows) for
  now. See `GroceryStore.Web/wwwroot/fonts/README.md` if you'd like to switch to the "Cairo" typeface used
  in the web UI — that step needs a font file this sandbox couldn't download.
- **Barcode scanner hardware integration**: the POS search box already accepts scanner input (scanners
  type + Enter like a keyboard), but there's no explicit scan-confirmation UX polish.
- **Client-side validation coverage**: HTML5 `required`/`min`/`max`/`maxlength` constraints and a few
  cross-field JS checks (e.g. selling price ≥ purchase price, at least one invoice line item) were added
  to the main forms (Products, Categories, Units, Customers, Suppliers, Expenses, Inventory
  adjust/count, Purchases, Sales/Purchase returns). Since the DTOs use FluentValidation rather than
  DataAnnotations, ASP.NET's unobtrusive client validation doesn't wire itself up automatically — the
  attributes were added by hand to mirror each validator. A few secondary forms (Sales/POS checkout,
  CashBox open/close) still rely mostly on server-side FluentValidation and could use the same treatment.
- **Settings screen writes to appsettings.json**: this needs the app's process to have write access
  to its own content root folder. Fine for the typical single-server on-prem setup this project
  targets; if you deploy somewhere with a read-only app folder (e.g. some containerized/IIS locked-down
  setups), swap `AppSettingsService` to write to a small JSON file elsewhere (or a DB table) instead.
- Let me know if you'd like me to harden any specific area further (automated tests, exact NuGet lockfile,
  a CI pipeline, or a deeper pass over the remaining forms).

## What this session added (round 3) — "التحليلات الذكية" (Smart Analytics)

A new module, alongside the existing Reports and AI Inventory Assistant, adding the four requested
AI/analytics features. Like the Inventory Assistant's reorder suggestions, everything here is
computed offline from the store's own data with statistics — no external AI/LLM API key needed.

- **`ISmartAnalyticsService` / `SmartAnalyticsService`** (`GroceryStore.Application`) — one service,
  four methods:
  - `GetDemandForecastAsync` — per-product demand forecast built from an 84-day sales history,
    with a **day-of-week seasonality profile** (so a product that mostly sells on weekends isn't
    flattened into a daily average) and a **recent-trend adjustment** (recent 42 days vs. older 42
    days, clamped to ±75% so a short spike can't blow up the projection). Produces 7-day/30-day
    forecasts, a "confidence" label based on how much history exists, and a recommended action.
    This is a genuine upgrade over `InventoryAssistantService.GetReorderSuggestionsAsync`'s flat
    30-day average — that method is left as-is (it still powers the Inventory Assistant widget),
    this is the more advanced version for the Reports side.
  - `GetPricingAlertsAsync` — flags any active product sold at a loss (selling price < purchase
    price) or with a margin below a 10% threshold, and suggests a selling price using the
    category's own median healthy margin (falling back to a flat 25% target when the category has
    no other profitable reference point).
  - `GetEmployeePerformanceAsync` — extends the existing cashier sales stats (invoice count,
    totals, average ticket, discounts given) with **shift-closing speed** (time between a shift's
    last sale and when it was actually closed), **cash variance** (counted vs. expected drawer
    cash), and **inventory-discrepancy involvement** (manual stock adjustments recorded under that
    user), combined into a single 0-100 score via min-max normalization across the cashiers in the
    report — a relative ranking for the period, not an absolute rating.
  - `GetMarketBasketAnalysisAsync` — classic market-basket analysis: for every pair of products
    that ever appear together on the same approved sales invoice within the date range, computes
    support/confidence/lift, so you can see which products are bought together more than chance
    alone would predict — the actionable signal for shelf placement or bundle promotions.
- **`SmartAnalyticsController` + `Views/SmartAnalytics/Index.cshtml`** (`GroceryStore.Web`) — a
  tabbed page (same style as `Reports/Index.cshtml`) under a new sidebar link "التحليلات الذكية",
  gated by the existing `Permissions.Reports` policy. The date-range filter only affects the
  employee-performance and market-basket tabs; demand forecasting and pricing alerts always run
  against the current data.
- Not yet wired: a scheduled digest/notification for new pricing alerts or high-risk stockouts
  (would follow the same `BackgroundService` pattern as `NotificationGenerationJob`), and a
  per-product forecast panel on the Product details page (`GetDemandForecastForProductAsync` is
  ready for that, just not called from a view yet).

### Round 3b — hooked up the real AI provider (`IAiChatClient`) for a narrative summary

The four features above are pure statistics and always work with zero configuration. On top of
that, `SmartAnalyticsService.GetAiInsightsAsync` optionally sends the **already-computed** numbers
(top stockout risks, pricing alerts, cashier scores, basket pairs — capped at 10 rows each to keep
the prompt small) to whichever provider is configured in Settings → المساعد الذكي (the same
`IAiChatClient` used by the Inventory Assistant chat), and asks it to write a short, prioritized
Arabic summary with concrete recommendations. It's explicitly instructed not to invent figures —
it only explains data it was given.

- `ISmartAnalyticsService.IsAiEnabled` / `GetAiInsightsAsync(...)` — new members.
- `SmartAnalyticsController.Index` calls it only when AI is enabled, and never blocks the page on
  it failing — the tables render regardless; the AI panel just doesn't show.
- The view shows one of three states above the tabs: the AI narrative card, a "enable it in
  Settings" hint if it's off, or a warning if the call failed (e.g. bad API key, provider
  timeout).


## What this session added

- **Professional UI redesign**: new design system (`wwwroot/css/site.css`) — branded color palette,
  Cairo Arabic typeface, collapsible/responsive sidebar with section grouping and active-link
  highlighting, redesigned header with a working notifications bell (`NotificationsViewComponent`,
  backed by the existing `INotificationService`), stat cards, and a restyled login screen.
- **Reports export (PDF/Excel)**: `IReportExportService` (`GroceryStore.Infrastructure/Reporting`) using
  QuestPDF and ClosedXML — new "تصدير PDF" / "تصدير Excel" buttons on the Reports screen download the
  full report set (financial summary + all seven report tables) for the selected date range.
- **Inventory count UX**: live client-side difference calculation as counted quantities are typed, a
  product search filter for large catalogs, discrepancy/summary stat cards, and a confirmation dialog
  before the irreversible "اعتماد ومطابقة" (reconcile) action.
- **Client-side validation** on the forms listed above.

## What this session added (round 2)

- **Site settings screen** (`/Settings`, Admin only — new `Permissions.SettingsManagement` policy):
  change the system/store name, address and phone from the UI. Persisted straight into
  `appsettings.json` (`GroceryStore.Infrastructure/Settings/AppSettingsService.cs`) rather than a
  DB table, so it needs no migration; `IOptionsMonitor<StoreOptions>` consumers (and the layout's
  brand text / `<title>` / PDF-Excel export header) pick up the change automatically.
- **Backup control**: the same Settings screen lists existing `.bak` files with size/date, lets you
  trigger a manual backup, download or delete any file, and restore from one (with a strong
  confirmation dialog — restoring is destructive and irreversible). A new `AutoBackupJob` hosted
  service checks an hourly schedule and, if "auto backup" is enabled on the Settings screen, creates
  a backup on the configured interval and prunes old files down to the configured retention count.
  Note: the app needs write access to the backup directory and to `appsettings.json` itself for this
  to work — typical for an on-prem single-server deployment, worth checking if you deploy differently.
- **DataTables.js removed entirely** — replaced with a small dependency-free `initSimpleTable()` in
  `site.js` (search + click-to-sort headers + client pagination) used on Units/Categories/Inventory.
  No table library is loaded anymore; jQuery stays only for jquery-validation-unobtrusive.
- **Full Arabic pass**: added `EnumDisplayExtensions` (`GroceryStore.Web/Extensions`) so every enum
  that reaches a view (invoice status, payment method, inventory transaction type, cash transaction
  type/source, expense category, notification type, and Identity role names) renders in Arabic
  instead of the raw C# member name — this was a real gap before (e.g. purchase invoice badges were
  showing "Approved"/"Draft" in English). Also removed the remaining English parentheticals
  (role picker, "Daily Closing" heading).

## Round 4 — customer-facing second-screen display

Note: credit sales themselves (POS "آجل"/"دفع جزئي" buttons, `Customer.CurrentBalance`, the
customer statement page, `CustomerService.RecordPaymentAsync`, and debt notifications/WhatsApp
reminders via `NotificationService`) were **already fully built** before this round — see
`SalesInvoiceService`, `CustomerService`, `CustomersController`/`Views/Customers/Statement.cshtml`,
and the `CustomerDebt` notification type. This round only adds the one genuinely missing piece:
a second-screen display facing the customer.

- **`CustomerDisplayHub`** (`GroceryStore.Web/Hubs`) — a small SignalR hub that relays live cart
  state from a cashier's POS tab to their customer display tab. Channels are keyed by cashierId so
  multiple simultaneous registers in a multi-terminal store don't cross-talk.
- **`CustomerDisplayController` / `Views/CustomerDisplay/Show.cshtml`** — `[AllowAnonymous]`
  (a customer standing at the counter obviously isn't logged into the POS; the page only ever
  shows what's already on the receipt). Full-screen, high-contrast, large-font layout with three
  states: an idle/welcome screen (store logo + name + clock), a live cart mirror, and a brief
  "شكرًا لتسوقكم معنا" thank-you screen after checkout (auto-reverts to idle after 8s).
- **`POS/Index.cshtml`** — a new "فتح شاشة العميل" (display icon) button opens
  `/CustomerDisplay/Show?cashierId=...` as a separate popup window (drag it to the second monitor,
  press F11 for kiosk mode). The existing cart/total logic now also pushes a compact update over
  SignalR on every change, and a `saleCompleted` event (paid amount, change, or "on credit") right
  after a successful checkout.
- **`Program.cs`** — registered SignalR (`AddSignalR()`) and mapped the hub at
  `/hubs/customer-display`.
- **`libman.json`** — added the `microsoft-signalr` client library (same restore mechanism as the
  existing bootstrap/jquery/Chart.js entries). **Run "Restore Client-Side Libraries" in Visual
  Studio (or `libman restore` from `GroceryStore.Web/`) once after pulling this** — there's no
  network access in the sandbox this was built in, so `signalr.min.js` isn't physically in
  `wwwroot/lib/signalr/` yet; the `<script>` reference in `Show.cshtml`/`POS/Index.cshtml` will
  404 until that restore runs.
- Not wired: nothing prompts the cashier to open the display — it's opt-in via the new button
  whenever a terminal actually has a second monitor attached. A per-terminal "always open on
  login" preference would be a natural follow-up if that's desirable.

## Round 5 — automatic supplier price comparison

A 5th tab in the same "التحليلات الذكية" page (`ISmartAnalyticsService.GetSupplierPriceComparisonAsync`):
reads approved purchase invoices from the last 180 days, normalizes every line to a price-per-
base-unit (so a supplier selling by the carton and another selling by the piece for the same
product are still directly comparable), and groups by product → supplier.

- **Comparison table**: every supplier who's sold you each product, with their last price, a
  quantity-weighted average price, last purchase date, and the cheapest one marked with a ✅/green
  row. The product's configured `PreferredSupplier` (from the Products screen) gets a ⭐ so you can
  see at a glance whether your "preferred" choice is actually the cheapest one.
- **Switch-opportunity table** (the automatic, actionable part): for every product where the
  supplier you *most recently* bought from isn't the cheapest known option (by ≥2%, to filter out
  rounding noise), it estimates what switching could have saved you, based on how much you've
  actually bought from that supplier in the lookback window.
- Products only ever bought from one supplier still show up in the comparison table (useful
  context) but obviously can't generate a switch opportunity.

