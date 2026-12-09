# Commission Manager

Commission Manager is an offline Windows desktop application for sales commissions, recruitment and product rewards, and Excel reporting. Both editions use the same source tree and calculation engine.

| Edition | Interface and accounting | Installer and portable download |
| --- | --- | --- |
| **Persian · فارسی** | Persian RTL interface, Persian calendar, Iranian Rial | [Installer](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.0/CommissionManager-Persian-Setup-win-x64.exe) · [Portable ZIP](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.0/CommissionManager-Persian-win-x64.zip) |
| **International** | English LTR interface, Gregorian calendar, 165 bundled currency codes and custom currencies | [Installer](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.0/CommissionManager-English-Setup-win-x64.exe) · [Portable ZIP](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.0/CommissionManager-English-win-x64.zip) |

Both editions are available from the [v1.2.0 release](https://github.com/sinadz670-art/CommissionManager/releases/tag/v1.2.0). Verify either download with the [shared SHA-256 manifest](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.0/SHA256SUMS.txt).

The editions can coexist under the same Windows user. Each has its own installer identity, settings, security configuration, backups, and database. Use Windows 10 version 2004 or newer, or Windows 11, on x64. The installers are unsigned. For portable use, extract the entire ZIP and run the application executable.

## Features

- Versioned commission methods with configurable sales, retail recruitment, wholesale recruitment, and fixed quantity-based Product Sales rewards.
- Seller-level assignments, period locking, audited revisions, and immutable financial snapshots.
- Seller and supervisor Excel exports, with independent supervisor payments and no requirement for Excel.
- Local SQLite storage and verified backups. The application works offline.

The Persian Edition uses [%LocalAppData% storage and the approved Rial rules](docs/BUSINESS_RULES-PERSIAN.md). It has a fixed monetary unit. The International Edition asks for a currency and password on first launch. It stores the currency definition with the method and period, preserving historical currency and precision when the default changes. [International currency catalog](docs/CURRENCIES.md)

![Persian method builder using synthetic data](docs/images/v1.2.0-method-builder-light.png)

![International dashboard using synthetic data](docs/images/english-dashboard.png)

## Build, test, and package

Check out main and install the .NET 10 SDK, PowerShell 7, and Inno Setup 6 on Windows. Restore may need access to NuGet. The published desktop application is self-contained.

~~~powershell
foreach ($edition in 'Persian', 'International') {
    dotnet restore CommissionManager.slnx --locked-mode "-p:Edition=$edition"
    dotnet build CommissionManager.slnx -c Release --no-restore "-p:Edition=$edition"
    dotnet test CommissionManager.slnx -c Release --no-build "-p:Edition=$edition"
}
pwsh -File scripts/Publish-Editions.ps1 -InnoCompiler ISCC
~~~

The Release suites passed 98 Persian tests and 117 International tests, with zero failures or skips. The default build is Persian. Outputs and intermediates are separated by edition. The distribution script creates four packages and one checksum manifest in a new directory under `artifacts/distribution/`. It uses an empty staging tree for each edition and creates distribution packages without running or installing an edition.

[Architecture](docs/ARCHITECTURE.md) · [International financial rules](docs/BUSINESS_RULES.md) · [Distribution](docs/DISTRIBUTION.md) · [Changelog](CHANGELOG.md) · [MIT license](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

