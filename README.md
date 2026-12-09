# Commission Manager — International Edition

Commission Manager is an offline Windows desktop app for calculating sales commissions, recruitment rewards, and fixed quantity-based Product Sales rewards. The International Edition uses an English left-to-right interface, Gregorian dates, and configurable currencies with exact minor-unit accounting. It exports seller and supervisor reports to Excel without requiring Excel.

| Edition | Interface and accounting | Downloads |
| --- | --- | --- |
| International | English LTR, Gregorian calendar, 165 bundled currency codes and custom units | [International v1.2.0-en](https://github.com/sinadz670-art/CommissionManager/releases/tag/v1.2.0-en) |
| Persian | Persian RTL, Persian calendar, Iranian Rial | [Persian v1.2.0](https://github.com/sinadz670-art/CommissionManager/releases/tag/v1.2.0) |

![English dashboard with synthetic EUR commission data](docs/images/english-dashboard.png)

![English seller performance report in dark theme](docs/images/english-seller-report.png)

[First-launch currency setup](docs/images/english-setup.png)

## Install and run

- Use 64-bit Windows 10 2004 or later or Windows 11. Run the unsigned `CommissionManager-English-Setup-win-x64.exe`, or extract the entire `CommissionManager-English-win-x64.zip` and run `CommissionManager.App.exe`.
- Verify the downloads using `SHA256SUMS-English.txt`. The packages include the Windows x64 .NET runtime and third-party notices. [Distribution terms](docs/DISTRIBUTION.md)
- On first launch, choose a currency and create a local Base Settings password. New periods use the default currency unless you select another before saving. Assign sellers methods and defaults that match their period’s currency.

The International Edition uses `%LocalAppData%\CommissionManager-English\` for its database, preferences, security configuration, logs, and backups. Its installer and shortcuts have separate identities. Verify and restore backups from the International Edition through Application Settings.

## Currency and reports

Choose or create a default currency in **Application Settings → Currency settings**. The application locks the currency definition when you save a method or period. Changing the default adds a choice for future records and preserves historical amounts, labels, rounding, and snapshots. Create a compatible method before assigning a seller to a period in a different currency. The dashboard currency filter selects periods, and totals belong to one selected period per view. No exchange rate is applied.

[Currency catalog](docs/CURRENCIES.md) · [Financial rules](docs/BUSINESS_RULES.md) · [Architecture](docs/ARCHITECTURE.md) · [Changelog](CHANGELOG.md)

## Build from source

Install the .NET 10 SDK, PowerShell 7, and Inno Setup 6 on Windows. Development may require internet access for NuGet restore. The application runs offline.

```powershell
dotnet restore CommissionManager.slnx --locked-mode
dotnet build CommissionManager.slnx -c Release --no-restore
dotnet test CommissionManager.slnx -c Release --no-build
pwsh -File scripts/Publish-Local.ps1 -InnoCompiler ISCC
```

Installer, portable archive, and checksums are generated under `artifacts/distribution/english/`. The publish script creates distribution files without installing the International Edition or changing any production shortcuts.

The Release build passed all 112 automated tests.

[MIT license](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)
