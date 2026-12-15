# Architecture

A build sets the MSBuild property Edition to Persian or International. Persian is the default. The build selects its application identity, culture, and schema through EditionProfile and the INTERNATIONAL_EDITION symbol. The configurations have separate bin and obj directories, and both reference the same projects and package versions.

~~~mermaid
flowchart TD
    WPF["WPF application and localized reports"] --> Application["Application contracts and validation"]
    WPF --> Reporting["Reporting and Excel"]
    Application --> Engine["Decimal calculation engine"]
    Application --> Domain["Domain and edition profile"]
    WPF --> Storage["SQLite implementation"]
    Storage --> Application
    Storage --> Engine
    Engine --> Domain
    Reporting --> Domain
~~~

| Concern | Shared implementation | Edition boundary |
| --- | --- | --- |
| Language and presentation | Shared WPF views and MVVM view models; neutral and Persian resource dictionaries provide user-facing labels | EditionPresentation selects culture, font, navigation direction, and WPF layout. EditionDates handles the Gregorian or Persian calendar, digit display, and date entry. |
| Financial rules | One engine computes thresholds, percentages, quantities, supervisor payments, rounding of final components, and totals. | Persian persists integer Rial. International persists integer minor units and carries the currency and scaling policy into reports and snapshots. |
| SQLite and backups | Shared EF Core context, migration stages, backup API, integrity and audit logic | Persian keeps its existing unmarked schema and migration history. International adds the currency migration and uses its existing SQLite application ID. Restore rejects a foreign edition before modifying the active database. |
| Security and runtime | Shared Base Settings gate and validation | Existing Persian portable/shortcut configuration path and local data root remain. International keeps first-run currency and password setup and its own paths. |
| Packaging | One publish driver and one parameterized Inno Setup script | Each edition has its original product identity, GUID, install path, shortcuts, mutex, and data. |

Localized text used by both editions is in EditionStrings.resx and EditionStrings.fa.resx. Edition-specific workflows such as International currency setup use the build profile. Existing standard-tier names and migrated component names remain unchanged within their edition so historical configurations retain their meaning.

A production database is never required for verification. Regression tests use temporary data and the desktop harness uses a separate Windows desktop and a randomly named temporary profile.

## Supervisor rates in v1.2.3

ComponentSupervisorRates adds a nullable scaled INTEGER to MethodComponents and a sparse JSON object of scaled integer overrides to SellerSettings and SellerPerformances. The key is the stable component ID. The scale is 10,000 per percentage point. Absent keys inherit the assigned method version. An explicit zero is stored. An SQLite trigger blocks changing the captured override map. No old values are rewritten. The seller standard reset and supervisor rate reset are independent. Back up before migration and restore the matching database with its previous binaries for rollback.
