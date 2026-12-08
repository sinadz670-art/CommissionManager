# Architecture and storage

## Solution

| Layer | Responsibility |
| --- | --- |
| Domain | Shared business records, financial input limits, exact rate encoding and Persian date conversion |
| Engine | Pure decimal sales, retail, wholesale and supervisor calculations with approved policy and versioned breakdowns |
| Application | Validation, approved policy registration, reporting models and local service contracts |
| Infrastructure | EF Core mapping, SQLite queries, write transactions, audit, migration and backup |
| Reporting | Shared report layout and ClosedXML export of stored or previewed engine results |
| App | Persian WPF shell, view models, presentation and navigation, local theme and preference state |

The project uses .NET 10, WPF UI, CommunityToolkit.Mvvm, EF Core SQLite, ClosedXML, LiveCharts2, FluentValidation and Serilog. WPF UI and SkiaSharp resolve Windows-specific assets at the Windows 10 SDK target level. Desktop runtime assets ship for Windows x64.

## Database model

| Table | Purpose and relationships |
| --- | --- |
| CommissionMethods | Editable display name and archive state with a unique normalized name |
| CommissionMethodVersions | Append-only version per method with its original name |
| CommissionLevels | Version-specific commission and supervisor multipliers, display order and unique sales thresholds |
| RewardLevels | Version-specific retail or wholesale entries. Kind is part of the unique threshold key so the two tables in the interface are independent |
| Sellers | Permanent identity and status with a unique normalized seller code |
| SellerSettings | One default method and standard values per seller |
| SalesPeriods | Persian year/month filter keys, campaign dates and state. Revisions link back to their immediately previous finalized period |
| SellerPerformances | One participant per seller and period with captured identity, exact method version, standards and performance |
| CommissionResults | One finalized commission and seller reward result per performance |
| SupervisorResults | One finalized supervisor contribution per performance |
| CalculationSnapshots | One immutable JSON projection per finalized participant containing report data, input values, rules, output breakdown and engine and approval versions |
| AuditLogs | Append-only audit of method, seller, performance, period and revision operations |

Money is stored as whole Rial in SQLite INTEGER columns. Configured percentages use signed 64-bit integers at a scale of 10,000 per percentage point. Engine arithmetic and snapshots retain decimal values. Chart plotting and Excel's numeric encoding use floating point at the presentation boundary. Excel cannot preserve arbitrary values above its 15-digit precision. Where numeric encoding would change a displayed value, the workbook writes exact text and marks the report with a note.

Period writes and finalization run in transactions. SQLite foreign keys, uniqueness and triggers protect integrity and lock finalized records. Finalization inserts component results and snapshots before updating the period state in the same transaction. Editing one commission method creates a new immutable version. Revision copies a finalized period into a new draft with original participant settings and records the correction reason. The source period remains available as a finalized record.

## Local recovery

Application data uses one WAL-mode database under `%LocalAppData%\CommissionManager\Data`. Reads, writes and maintenance use coordinated database sessions. An application mutex limits simultaneous sessions for the same Windows user session. SQLite enforces atomic commits, file locking and foreign keys. Schema changes use EF Core migrations and a baseline snapshot. Run a forward migration and retain its versioned model snapshot when extending the database. Keep the existing checks and immutability triggers when a migration rebuilds their tables.

Backups use the SQLite Backup API. A backup becomes visible after integrity and foreign-key checks succeed. Restore stages the chosen backup, verifies its schema and integrity, applies supported migrations to the staging copy, then creates a protective copy before replacing the live contents through the Backup API. Manual, pre-migration and pre-restore backups are outside automatic daily retention. The installer keeps business data outside its files and registry scope.

## 1.1.0 owner changes

Base Settings authentication reads an owner-editable JSON file at the shared navigation gate. The root shortcut passes its path explicitly. Installed and portable executables use a sibling file by default. Seller-report confidentiality and inclusive whole-Rial bounds are implemented in the shared report layout used by WPF and ClosedXML. The calculation engine retains exact interval endpoints.

Migration `20261206000200_LockPerformanceMethodVersion` adds a SQLite trigger that rejects changes to an existing participation's `MethodVersionId`. Restoration resolves the expected schema from the backup's applied migration history, validates it, and upgrades the staged copy before replacing the live database.

Migration `20261207000100_LockPerformanceStandardValues` adds a second trigger for the copied sales target, commission rate, retail reward and wholesale reward. Both triggers protect draft and finalized rows. The Application save contract takes the period ID, participation ID and performance inputs, keeping assigned settings out of the write.

## 1.2.0 versioned calculation components

Each item has a stable identifier, calculation type, user-defined display name and position within a method version. Renaming or moving an item preserves its ID. Duplicating an item or method allocates a new ID. The engine dispatches by type and delegates Period Commission and recruitment to the same decimal calculation routines used by earlier versions.

```mermaid
flowchart LR
    A[Versioned method rules] --> D[Assigned participation]
    B[Seller component defaults] --> D
    C[Draft display name] --> D
    E[Editable performance] --> F[Commission engine]
    D --> F
    F --> G[Versioned snapshot and integer payables]
    G --> H[Seller and supervisor report layouts]
    H --> I[WPF and Excel]
```

| Added or extended table | Keys and purpose |
| --- | --- |
| CommissionMethodVersions | `Dynamic` is a SQLite integer flag. Existing versions use the legacy calculation and storage adapter |
| MethodComponents | Primary key `(VersionId, ComponentId)`. Unique `(VersionId, Position)`. Version owns the calculation type, name and position |
| ComponentLevels | Primary key `(VersionId, ComponentId, Position)`. Unique thresholds within each versioned component. Type determines whether values are counts, whole Rial or fixed-scale percentages |
| SellerComponentDefaults | Primary key `(SellerId, ComponentId)`. Stores reusable per-seller standards for that component ID |
| PerformanceComponents | Primary key `(PerformanceId, ComponentId)`. Foreign keys link the participation and exact rule version. Assigned target, rate and reward are immutable. Sales or quantity can change in draft only |
| PeriodComponentNames | Primary key `(PeriodId, ComponentId)`. Draft alias applies to participating sellers using that identity. The name is locked at finalization |
| ComponentPayables | Primary key `(PerformanceId, ComponentId)`. Whole-Rial seller amounts and nullable supervisor amounts are immutable |
| CommissionResults | Added the whole-Rial `Product` total. The original `Benefits` field retains its pre-1.2 subtotal meaning and constraint. Total seller benefits equal `Benefits + Product` |

Migration `20261208084804_DynamicCommissionComponents` adds these tables, columns and protections. It projects each existing method version's three types and all former levels into normalized component rows using deterministic IDs. It leaves all existing rows, fixed-period assignments and JSON values intact. Component snapshot schema 2 captures the exact rules, assigned settings, inputs, aliases, breakdowns and totals. The report reader accepts unversioned 1.1.2 snapshots as schema 1 and reads their original amounts.
