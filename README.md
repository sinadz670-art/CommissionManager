# Commission Manager

Commission Manager is an offline Windows desktop application for sales commissions, recruitment and product rewards, and Excel reporting. Both editions use the same source tree and calculation engine.

| Edition | Interface and accounting | Installer and portable download |
| --- | --- | --- |
| **Persian · فارسی** | Persian RTL interface, Persian calendar, Iranian Rial | [Installer](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-Persian-Setup-win-x64.exe) · [Portable ZIP](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-Persian-win-x64.zip) |
| **International** | English LTR interface, Gregorian calendar, 165 bundled currency codes and custom currencies | [Installer](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-English-Setup-win-x64.exe) · [Portable ZIP](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-English-win-x64.zip) |

Both editions are available from the [v1.2.4 release](https://github.com/sinadz670-art/CommissionManager/releases/tag/v1.2.4). Verify either download with the [shared SHA-256 manifest](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/SHA256SUMS.txt).

The editions can coexist under the same Windows user. Each has its own installer identity, settings, security configuration, backups, and database. Use Windows 10 version 2004 or newer, or Windows 11, on x64. The installers are unsigned. For portable use, extract the entire ZIP and run the application executable.

## What’s new in v1.2.4

- Seller settings follow the selected method and load each component’s defaults while preserving saved overrides.
- Product Sales supports independent percentage rewards for multiple products. Convert older fixed rewards explicitly.
- Supervisor rates are set per component and can be overridden with 0%. Only supervisor reports and exports show the payment breakdown.
- Base Settings has collapsible cards, a jump list and more readable forms and tier tables.

![Persian tests](https://img.shields.io/badge/Persian_tests-117_passing-217346) ![International tests](https://img.shields.io/badge/International_tests-140_passing-217346)

## راهنمای فارسی

نسخهٔ فارسی دارای رابط راست‌به‌چپ، تقویم شمسی و مبالغ ریالی است. نسخهٔ بین‌المللی دارای رابط انگلیسی، تقویم میلادی و ارز قابل تنظیم است. هر نسخه پایگاه داده و تنظیمات جداگانه دارد.

برای نصب یا دریافت نسخهٔ قابل حمل از جدول بالا استفاده کنید. نسخهٔ قابل حمل را کامل از فایل ZIP خارج کنید و برنامه را اجرا کنید. نصب‌کننده‌ها امضای دیجیتال ندارند.

در نسخهٔ ۱٫۲٫۴، تنظیمات پیش‌فرض فروشنده از روش انتخاب‌شده بارگیری می‌شود. پاداش درصدی فروش کالایی و نرخ مستقل پورسانت مسئول فروش، شامل صفر درصد، برای هر مؤلفه قابل تنظیم است.

## Features

- Versioned commission methods with configurable sales, retail recruitment, wholesale recruitment, and quantity-tier Product Sales rewards.
- Seller-level assignments, period locking, audited revisions, and immutable financial snapshots.
- Seller and supervisor Excel exports, with independent supervisor payments and no requirement for Excel.
- Local SQLite storage and verified backups. The application works offline.

The Persian Edition uses [%LocalAppData% storage and the approved Rial rules](docs/BUSINESS_RULES-PERSIAN.md). It has a fixed monetary unit. The International Edition asks for a currency and password on first launch. It stores the currency definition with the method and period, preserving historical currency and precision when the default changes. [International currency catalog](docs/CURRENCIES.md)

![Persian Base Settings with synthetic data](docs/images/v1.2.4-persian-components.png)

![International Base Settings with synthetic data](docs/images/v1.2.4-english-components.png)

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

The default build is Persian. Outputs and intermediates are separated by edition. The distribution script creates four packages and one checksum manifest in a new directory under `artifacts/distribution/`. It uses an empty staging tree for each edition and creates distribution packages without running or installing an edition.

[Architecture](docs/ARCHITECTURE.md) · [International financial rules](docs/BUSINESS_RULES.md) · [Distribution](docs/DISTRIBUTION.md) · [Changelog](CHANGELOG.md) · [MIT license](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

