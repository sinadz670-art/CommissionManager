# Commission Manager

Commission Manager is an offline Windows desktop application for sales commissions, recruitment and product rewards, and Excel reporting. Both editions use the same source tree and calculation engine.

| Edition | Interface and accounting | Installer and portable download |
| --- | --- | --- |
| **Persian · فارسی** | Persian RTL interface, Persian calendar, Iranian Rial | [Installer](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-Persian-Setup-win-x64.exe) · [Portable ZIP](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-Persian-win-x64.zip) |
| **International** | English LTR interface, Gregorian calendar, 165 bundled currency codes and custom currencies | [Installer](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-English-Setup-win-x64.exe) · [Portable ZIP](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/CommissionManager-English-win-x64.zip) |

Both editions are available from the [v1.2.4 release](https://github.com/sinadz670-art/CommissionManager/releases/tag/v1.2.4). Verify either download with the [shared SHA-256 manifest](https://github.com/sinadz670-art/CommissionManager/releases/download/v1.2.4/SHA256SUMS.txt).

The editions can coexist under the same Windows user. Each has its own installer identity, settings, security configuration, backups, and database. Use Windows 10 version 2004 or newer, or Windows 11, on x64. The installers are unsigned. For portable use, extract the entire ZIP and run the application executable.

[English password guide](#base-settings-password-setup-and-management) · [راهنمای فارسی رمز عبور](#راهنمای-تعیین-و-تغییر-رمز-عبور-تنظیمات-پایه)

## Base Settings Password Setup and Management

1. On first launch, choose a default currency. On a fresh profile, enter the same new password in **Create a Base Settings password** and **Confirm password**. Use 8 to 256 characters, then select **Continue**.
2. To change the password, press **Win+R**, enter `%LocalAppData%\CommissionManager-English\Settings`, and press **Enter**. Open `security.json` in Notepad. Replace the text inside the quotes after `baseSettingsPassword` with your new password, keep the JSON syntax, and save.
3. Open **Base Settings** and enter the new password. The app reads the file when you submit the unlock form. The password is case-sensitive.

The installer defaults to `%LocalAppData%\Programs\CommissionManager-English`. The installed and portable editions both use `%LocalAppData%\CommissionManager-English\Settings\security.json` for the current Windows user, even when you install or extract the app to a different folder. They share this file with each other and keep it separate from the Persian Edition’s configuration.

If the file is missing after currency setup, the setup wizard will not reopen just to create it. Create `security.json` in the Settings folder using the example below. In Notepad, use **Save As**, select **All files**, and save as `security.json` with UTF-8 encoding. Check that the actual filename does not end in `.txt`. Replace `YOUR_PASSWORD` with a password you choose.

```json
{
  "baseSettingsPassword": "YOUR_PASSWORD"
}
```

If the file is missing, unreadable, or invalid, Base Settings stays locked. Make sure the file contains valid JSON with one `baseSettingsPassword` string that is not empty or whitespace only. An upgrade leaves the existing password file in the Windows user’s Settings folder.

The password controls access to Base Settings only. The JSON stores it as plain text, and the database is not encrypted by this feature. Keep your security file private. Public packages include an empty template and contain no personal password.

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

### راهنمای تعیین و تغییر رمز عبور تنظیمات پایه

1. مسیر پیش‌فرض نصب `%LocalAppData%\Programs\CommissionManager` است. کلیدهای **Win+R** را بزنید، مسیر را وارد کنید و **Enter** را بزنید. اگر هنگام نصب پوشهٔ دیگری انتخاب کرده‌اید، همان پوشه‌ای را باز کنید که `CommissionManager.App.exe` در آن قرار دارد.
2. در همان پوشه، فایل `security.example.json` را با Notepad باز کنید یا یک فایل متنی جدید بسازید و نمونهٔ زیر را در آن قرار دهید. به‌جای `YOUR_PASSWORD` رمز دلخواهتان را بنویسید و علامت‌های نقل‌قول را نگه دارید.
3. در Notepad از **Save As** استفاده کنید. نوع فایل را روی **All files (*.*)** بگذارید، نام را دقیقاً `security.json` و کدگذاری را **UTF-8** انتخاب کنید. فایل را کنار `CommissionManager.App.exe` ذخیره کنید. در File Explorer نمایش پسوند فایل‌ها را فعال کنید و مطمئن شوید نام فایل `security.json.txt` نشده است.
4. در برنامه، **تنظیمات پایه** را باز کنید و رمز را وارد کنید. برای تغییر رمز، همان `security.json` را در Notepad باز کنید، مقدار `baseSettingsPassword` را عوض کنید و فایل را ذخیره کنید. در درخواست بعدی از رمز جدید استفاده کنید. بزرگی و کوچکی حروف اهمیت دارد.

```json
{
  "baseSettingsPassword": "YOUR_PASSWORD"
}
```

در نسخهٔ قابل حمل، ابتدا کل فایل ZIP را از حالت فشرده خارج کنید و `security.json` را کنار فایل اجرایی در پوشهٔ استخراج‌شده قرار دهید. اگر میان‌بر را با گزینهٔ `--security-config` تنظیم کرده‌اید، فایل مشخص‌شده در همان میان‌بر را ویرایش کنید.

اگر فایل وجود نداشته باشد، قابل خواندن نباشد یا JSON نامعتبر باشد، تنظیمات پایه قفل می‌ماند. مقدار `baseSettingsPassword` باید یک رشتهٔ غیرخالی باشد و فقط از فاصله تشکیل نشده باشد. نصب‌کننده هنگام ارتقا روی فایل رمز موجود نمی‌نویسد. اگر نسخهٔ قابل حمل را در پوشهٔ جدیدی استخراج می‌کنید، فایل `security.json` خودتان را هم به پوشهٔ جدید منتقل کنید.

این رمز فقط دسترسی به تنظیمات پایه را کنترل می‌کند. فایل JSON رمز را به‌صورت متن ساده نگه می‌دارد و پایگاه داده را رمزنگاری نمی‌کند. فایل حاوی رمز را با دیگران به اشتراک نگذارید. بسته‌های عمومی فقط یک نمونهٔ خالی دارند و هیچ رمز شخصی در آن‌ها قرار نگرفته است.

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

