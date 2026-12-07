# Commission Manager | مدیریت پورسانت

![Version 1.1.2](https://img.shields.io/badge/version-1.1.2-206e68)
![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)
![C#](https://img.shields.io/badge/C%23-WPF-6e4a9e)
![SQLite](https://img.shields.io/badge/storage-SQLite-003b57)
![Windows x64](https://img.shields.io/badge/platform-Windows%20x64-1572b6)
![Offline](https://img.shields.io/badge/runtime-offline-287a57)
![Persian RTL](https://img.shields.io/badge/interface-Persian%20RTL-287a57)
![79 passing tests](https://img.shields.io/badge/tests-79%20passing-287a57)

[English](#english) · [فارسی](#فارسی) · [Architecture](docs/ARCHITECTURE.md) · [Calculation rules](docs/BUSINESS_RULES.md) · [Changelog](CHANGELOG.md)

## English

Commission Manager is an offline Persian desktop application for sales commissions in Rial. It manages sales periods and seller performance, calculates retail and wholesale rewards and supervisor commissions, and exports seller reports to Excel. Monthly and yearly history, versioned commission methods, and immutable finalized snapshots preserve the inputs and results of earlier periods. The interface supports Persian right-to-left layout, the Persian calendar, and light and dark themes.

![Light theme dashboard with synthetic data](docs/images/dashboard-light.png)

![Dark theme dashboard with synthetic data](docs/images/dashboard-dark.png)

### Install or run portable

Use Windows 10 version 2004 or Windows 11 on x64. The installer and portable ZIP include the .NET runtime. Download the installer, portable ZIP, or SHA-256 manifest from the release page. The Windows installer is unsigned. [v1.1.2 downloads](https://github.com/sinadz670-art/CommissionManager/releases/tag/v1.1.2)

Review the Windows SDK terms included in the installer and portable ZIP before use. The project source uses the MIT license. [MIT license](LICENSE) · [Distribution terms](docs/DISTRIBUTION.md)

- Run `CommissionManager-Setup-win-x64.exe` to install for the current Windows user.
- For portable use, extract the full `CommissionManager-win-x64.zip` and run `CommissionManager.App.exe`.
- Both distributions use the same local data location for the current Windows user.

### Configure Base Settings

Copy `security.example.json` to `security.json` in the same folder as the installed or portable executable. Set `baseSettingsPassword` to your own nonempty password. For the project’s generated shortcut, use the configuration in the project root. For a build launched directly, use the folder of the executable or supply an absolute file path with `--security-config`. Keep your completed file private. The application reads it locally and locks **تنظیمات پایه** when the configuration is unavailable.

### Data and recovery

The SQLite database is `%LocalAppData%\CommissionManager\Data\commission.db`. Preferences, logs, and backups are stored separately under `%LocalAppData%\CommissionManager`. In **تنظیمات نرم‌افزار**, create a backup before moving data or changing installations. Restore from the same screen. The application validates the restore candidate and makes a protective backup before replacing the active database.

### Build from source

Install the .NET 10 SDK on Windows x64. Install PowerShell 7 and Inno Setup 6 to build distribution packages. Dependency restore may require internet access. Application runtime and storage are local.

```powershell
dotnet restore CommissionManager.slnx --locked-mode
dotnet build CommissionManager.slnx -c Release --no-restore
dotnet test CommissionManager.slnx -c Release --no-build
pwsh -File installer/Build-Release.ps1 -InnoCompiler ISCC
```

Provide the path to `ISCC.exe` if it is outside `PATH`. Distribution output goes to `artifacts\`. The current suite has 79 passing automated tests. The solution uses C# and WPF for the interface, a decimal calculation engine, EF Core with SQLite for persistence, and ClosedXML for Excel exports. See the architecture for layer boundaries and storage details. [Architecture](docs/ARCHITECTURE.md)

Base Settings protection is a local application control. Protect access to the Windows profile and the configuration file. Excel exports exceptionally large values as exact text when numeric cells would lose precision. [Third-party notices](THIRD_PARTY_NOTICES.md)

## فارسی

مدیریت پورسانت، برنامهٔ آفلاین ویندوز برای ثبت عملکرد فروشندگان و محاسبهٔ پورسانت فروش، پاداش خرده‌فروشی و عمده‌فروشی و پورسانت سرپرستان به ریال است. برنامه سوابق ماهانه و سالانه، نسخه‌های روش محاسبه و گزارش‌های نهایی را نگه می‌دارد و خروجی اکسل می‌دهد. رابط فارسی راست‌به‌چپ، تقویم شمسی و پوستهٔ روشن و تیره در دسترس است.

### نصب و اجرای قابل حمل

به ویندوز ۱۰ نسخهٔ ۲۰۰۴ یا ویندوز ۱۱ با معماری x64 نیاز دارید. نصب‌کننده یا فایل ZIP را از صفحهٔ انتشار دریافت کنید. برای نسخهٔ قابل حمل، کل فایل را استخراج و `CommissionManager.App.exe` را اجرا کنید. نصب‌کننده امضای دیجیتال ندارد. [دریافت نسخهٔ ۱٫۱٫۲](https://github.com/sinadz670-art/CommissionManager/releases/tag/v1.1.2)

### رمز تنظیمات پایه

فایل `security.example.json` را در کنار فایل اجرایی با نام `security.json` کپی کنید و برای `baseSettingsPassword` رمز دلخواه و غیرخالی بگذارید. اگر از میان‌بر تولیدشدهٔ پروژه استفاده می‌کنید، فایل تنظیمات را در ریشهٔ پروژه قرار دهید. فایل تکمیل‌شده را خصوصی نگه دارید.

### داده‌ها و پشتیبان‌گیری

پایگاه داده در `%LocalAppData%\CommissionManager\Data\commission.db` قرار دارد. از بخش **تنظیمات نرم‌افزار** می‌توانید پشتیبان بگیرید یا نسخهٔ قبلی را بازیابی کنید. برنامه پیش از جایگزینی پایگاه داده، فایل پشتیبان را بررسی و از داده‌های فعال یک نسخهٔ محافظ تهیه می‌کند.

### ساخت برنامه

برای ساخت از .NET 10 SDK روی ویندوز x64 استفاده کنید و فرمان‌های بخش انگلیسی را اجرا کنید. ساخت بستهٔ نصب به PowerShell 7 و Inno Setup 6 نیاز دارد. برنامه با C#‎، WPF، SQLite و ClosedXML ساخته شده است و هر ۷۹ آزمون خودکار را گذرانده است. مقادیر بزرگ‌تر از دقت عددی اکسل به‌صورت متن دقیق صادر می‌شوند.
