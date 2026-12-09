# International Edition architecture

## Runtime layers

The WPF app handles English presentation, input, first launch, and local preferences. The domain holds currencies, stable component identifiers, rules, and invariant English/Gregorian helpers. Application contracts pass typed values. The calculation engine operates on decimal minor units, with the same approved formulas as the Persian edition. Infrastructure persists normalized business data in SQLite via EF Core. Reporting renders typed report sections in WPF and writes them to Excel with ClosedXML.

```mermaid
flowchart LR
    A[Bundled currency catalog and local preferences] --> B[Assigned method and period currency]
    B --> C[Integer minor-unit inputs]
    C --> D[Decimal calculation engine]
    D --> E[Immutable period snapshots]
    E --> F[English WPF and Excel reports]
```

## Storage and isolation

The assembly uses `%LocalAppData%\CommissionManager-English\`; the per-user installer uses `%LocalAppData%\Programs\CommissionManager-English\`. Installer AppId is `2EA384D6-84FD-457C-9261-12917C1C4CF8`. The app mutex is `Local\CommissionManager.English.Desktop`. The Persian edition uses different locations and identities.

The SQLite header includes an International Edition application identifier. Opening or restoring a database from a different edition fails validation. The same SQLite Backup API validates and stages backups before live replacement. Settings and password configuration are under the English data directory; currency catalog overrides and the default are separate local settings. Back up the settings directory separately if you need to preserve them together with SQLite data.

Methods and periods capture a versioned currency definition. SQLite triggers protect the definitions and reject incompatible participation workflows. Legacy-shaped snapshots from the International migration test fixtures retain the previous minor-unit interpretation. The International Edition has no import path for a Persian production database. A period revision carries the parent currency and assigned values. Seller settings can be updated for a future period independently.

## Outputs

Dashboard charts receive floating-point values only at the plotting boundary. Excel uses major-unit decimal values with explicit currency-code formats where the value round-trips exactly through Excel’s numeric representation. Values beyond Excel’s precision are exported as exact text. Seller workbooks never include supervisor calculation details.
