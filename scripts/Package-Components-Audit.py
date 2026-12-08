"""Assemble verified Commission Manager 1.2.0 evidence using an explicit allowlist."""
from datetime import datetime
import json
import re
import sqlite3
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parents[1]
artifacts = root / "artifacts"
evidence = artifacts / "verification-120"
desktop = evidence / "desktop"
reports = artifacts / "audit" / "1.2.0"
reports.mkdir(parents=True, exist_ok=True)
archive = artifacts / "CommissionManager-Audit-Package.zip"

def write(name, content):
    (reports / name).write_text(content.strip() + "\n", encoding="utf-8")

def read(path):
    return path.read_text(encoding="utf-8-sig").strip()

def table(headers, rows):
    return ("| " + " | ".join(headers) + " |\n|" + "|".join("---" for _ in headers) +
            "|\n" + "\n".join("| " + " | ".join(map(str, row)) + " |" for row in rows))

runs = []
raw_results = sorted((evidence / "final-tests").glob("final-120*.trx"))
assert len(raw_results) == 2
for result in raw_results:
    document = ET.parse(result).getroot()
    stats = document.find(".//{*}Counters").attrib
    timing = document.find("{*}Times").attrib
    seconds = (datetime.fromisoformat(timing["finish"]) - datetime.fromisoformat(timing["start"])).total_seconds()
    suite = document.find(".//{*}TestMethod").get("codeBase").replace("\\", "/").rsplit("/", 1)[-1]
    runs.append((suite, stats["passed"], stats["failed"], stats["notExecuted"], f"{seconds:.2f}"))
assert sum(int(x[1]) for x in runs) >= 93 and all(x[2:4] == ("0", "0") for x in runs)
build = json.loads(read(evidence / "release-proof.json"))
assert build["version"] == "1.2.0.0" and build["testedAssemblyMatches"]

write("AUDIT_SUMMARY.md", """# Commission Manager 1.2.0 audit summary

## Release gate

The self-contained Windows x64 candidate exercised the requested dynamic workflow against a synthetic profile. The release assembly matched the tested candidate. The root shortcut launched the stable 1.2.0 executable. A verified SQLite Backup API copy was made before the production migration and retained separately from automatic rotation.

## Scope

Method versions now own ordered calculation components. Multiple instances have independent types, names, settings, performance and results. Legacy methods map to their original three types. The dashboard separates Product Sales rewards from supervisor liabilities. Both reports export their WPF presentation data directly to XLSX.

The existing 79 automated tests were retained and 14 cases were added. The Release solution build produced zero warnings and errors. The audit records scoped desktop, integration, financial, migration, backup and performance evidence. Keyboard sequences used routed input with synthetic Windows modifier state. Hardware keyboard entry, native DPI variants and a network-isolated host test were outside the measured 1.2.0 checks.

See TEST_REPORT.md, MIGRATION_AND_HISTORY.md, FINANCIAL_ENGINE_REPORT.md, and the linked evidence files in this package.
""")

write("TEST_REPORT.md", f"""# Automated and desktop verification

## Automated results

Previous 1.1.2 baseline: 79 cases. Release build passed with zero errors and zero warnings. Raw TRX result files retain cases, outcomes and timings. Machine and account paths were sanitized for this review package.

{table(("Suite", "Passed", "Failed", "Skipped", "Elapsed seconds"), runs)}

The engine suite validates tier boundaries and exact Rial rounding. Integration checks database constraints, new and legacy assignments, immutable historical snapshots, reports, XLSX precision, backups and restores. The 1.1.2 compatibility test upgrades old fixed methods, reconciles the preserved snapshot and checks a pre-migration backup.

## Desktop workflow

{read(desktop / "desktop-components.txt")}

{read(desktop / "desktop-reopen.txt")}

Both workbooks were saved through the real Windows dialogs. The in-process harness exercised the self-contained application's WPF command and routed-input handlers. It used synthetic keyboard state and performed process-level restart verification. Screenshots capture the actual WPF visual tree.

## Distribution

Shortcut startup to main-window discovery took {build['launchToWindowMilliseconds']:.0f} ms in one local observation. Version {build['version']}. Installer signature: {build['releaseInstallerSignature']}. The archive includes separate installer and portable verification output.

No coverage percentage was collected for this release.
""")

write("FINANCIAL_ENGINE_REPORT.md", """# Financial engine and workbook verification

Product Sales pays the fixed whole-Rial amount for the highest minimum quantity the seller reaches. Each Product Sales instance uses its own nonnegative integer quantity and levels. A count below all levels pays zero. The display upper limit is next minimum minus one. The final level displays «بدون سقف».

| Quantity | Independent expectation at 5 → 50,000,000 and 10 → 120,000,000 | Verified |
| ---: | ---: | --- |
| 0 | 0 | Engine xUnit |
| 4 | 0 | Engine xUnit |
| 5 | 50,000,000 | Engine xUnit |
| 9 | 50,000,000 | Engine xUnit |
| 10 | 120,000,000 | Engine xUnit |
| 100 | 120,000,000 | Engine xUnit |
| 2,147,483,647 | 120,000,000 | Engine xUnit |

The xUnit tier fixture uses corresponding fixed payouts 50,000,000 and 120,000,000 Rial. A separate test covers a zero threshold and 999,999,999,999,999 Rial. Duplicate thresholds, negative tiers, unexpected sales on a product component, injected assignment IDs and invalid quantities are rejected.

The synthetic desktop seller earned 12,000 Rial from 1,000,000 × 1.2%, 253 from 101 × 250% rounded away from zero, and 5,000,000 + 8,000,000 + 3,000,000 from three independent Product Sales components. Expected and actual seller total: **16,012,253 Rial**. The supervisor earned **3,000 Rial** from 1,000,000 × 0.3%. Product Sales and recruitment did not affect supervisor pay. Company total was **16,015,253 Rial**.

The integration scenario adds a second applicable Period Commission with 150 Rial sales at 1% and a supervisor multiplier of 100%. Both independent component payouts are 2 Rial after rounding. Expected and actual totals: **16,012,255 Rial to the seller**, **3,002 Rial to the supervisor**. The seller workbook lacks supervisor columns. The supervisor workbook contains the separate rates, contribution rows, seller totals and period total. Both workbook types retain RTL layout and the exporter uses exact text when Excel's numeric precision would round a value.
""")

write("MIGRATION_AND_HISTORY.md", f"""# Migration and historical compatibility

Migration: `20261208084804_DynamicCommissionComponents`.

This forward migration adds tables, columns, and triggers. It deterministically maps each prior method version's commission, retail and wholesale rules to the same three components. Product Sales is opt-in. Existing legacy reports still read their original results and snapshot JSON. Newly finalized dynamic reports use schema 2. Direct writes to assigned method versions, selected standards, and finalized results are covered by SQLite guards and integration tests.

{read(evidence / 'copy-migration.txt')}

{read(evidence / 'production-migration.txt')}

The pre-deployment backup includes the verified database and original preferences when present. Private files and their raw hashes are kept outside this package. The built-in SQLite migration backup provides an additional local restore point. If an older binary is needed, use the pre-upgrade database copy through the supported recovery path.
""")

measurements = json.loads(read(evidence / "bench" / "performance.json"))
datasets = [x for x in measurements if x["operation"] == "dataset"]
assert [x["count"] for x in datasets] == [20, 100, 500] and all(x["dynamicComponents"] for x in datasets)
write("PERFORMANCE_REPORT.md", f"""# Performance observations

Windows 10 Pro 19045 x64, Intel Core i3-7100 at 3.90 GHz, two cores and 7.9 GiB RAM. A C# stopwatch measured each operation on the same host. The fixture had four commission methods of varying component counts. It covered five Persian-calendar years, 64 periods and two finalized periods per dataset. Working set and peak values are the benchmark process at operation end. Sample creation is excluded from operation timings. These are single observed samples sharing the OS cache.

{table(("Sellers", "Periods", "Performance rows", "SQLite bytes"), [(x["count"], x["periods"], x["performanceRows"], x["bytes"]) for x in datasets])}

{table(("Sellers", "Operation", "Wall ms", "CPU ms", "Working MiB", "Peak MiB"),
       [(x["count"], x["operation"], x["ms"], x["cpuMs"], round(x["workingBytes"] / 1048576, 1),
        round(x["peakWorkingBytes"] / 1048576, 1)) for x in measurements if "ms" in x])}
""")

write("PROJECT_STATE.md", """# Commission Manager 1.2.0 handoff

The application is a Persian RTL Windows x64 WPF desktop tool for offline sales commissions, recruitment rewards, and quantity-based Product Sales in Rial. Seller and supervisor workbooks use ClosedXML. SQLite data lives under the user's local CommissionManager profile. The engine uses decimal calculations with independent whole-Rial rounding. EF Core migrations and the SQLite Backup API handle local upgrades and recovery.

Read BUSINESS_RULES.md for approved formulas and ARCHITECTURE.md for storage and project boundaries. The 1.2.0 schema uses independent method component IDs within versioned rule sets, dynamic seller defaults and captured period standards. Finalized reports use immutable legacy or component snapshots. Use the document named MIGRATION_AND_HISTORY.md before staging future changes.

Build on Windows with .NET 10 and locked NuGet restore. Run `dotnet build CommissionManager.slnx -c Release`, `dotnet test CommissionManager.slnx -c Release --no-build`, then `pwsh -File scripts/Publish-Local.ps1 -InnoCompiler ISCC`. The project shortcut launches the stable self-contained binary. The root security.json configuration is private and ignored. The installer is unsigned.

All release automated tests passed. A synthetic WPF workflow created, finalized and reopened a five-component period. See TEST_REPORT.md for scope and measurement limits. No outstanding formula decision was introduced. Aggregate sales is omitted when more than one Period Commission component could describe the same transactions. Baseline third-party licenses and first-party MIT terms are retained.
""")

write("REQUIREMENTS_COVERAGE.md", """# 1.2.0 verification scope

| Requirement | Evidence |
| --- | --- |
| Optional repeated component types, independent names and order | ComponentWorkflowTests, desktop-components.txt and method captures |
| Authentication and authorized draft alias | Desktop rejection, successful unlock and separately authenticated draft alias. Integration rejects alias changes after finalize |
| Product Sales independent thresholds and payments | ComponentEngineTests and FINANCIAL_ENGINE_REPORT.md |
| Dynamic standards and performance, locked assignments | ComponentWorkflowTests and desktop performance capture |
| Seller and supervisor viewer and XLSX | Both synthetic files saved through the Windows dialogs, integration asserts persisted values and confidentiality |
| Backward-compatible upgrade and historical protection | MIGRATION_AND_HISTORY.md, component and inherited integration suites |
| Dashboard rewards and guards against overlapping sales or revision totals | Desktop dashboard, report assertions for ambiguous inputs, one period per dashboard selection |
| Distribution and data preservation | release-proof.json, DISTRO_VERIFICATION.txt and SHA256SUMS.txt |
| Layout, keyboard and themes | Desktop WPF screenshots and routed key interaction. No physical keyboard or alternate DPI verification |
| Offline design | All dependencies and assets are local at runtime. Network-isolated runtime and repeat dependency vulnerability audit were outside this release's test scope |
""")

write("UI_UX_REPORT.md", """# Desktop UI observations

- Base Settings requested a password and rejected an incorrect one. The method builder previewed the selected component counts and displayed five independently named panels.
- In the editable grid, twenty consecutive level adds kept cell selection valid. Deletion, component duplication, reordering, required-field validation and routed Tab and Shift+Tab were exercised. Changing the method's display name did not change the historical report title.
- The seller form showed only the monetary defaults needed by the assigned method. The period form grouped the actuals with read-only, copyable assignment values. The audit checked that those fields were outside the tab sequence.
- Period entry grouped Rial input and accepted Persian, Arabic and English digits. A routed wheel event moved the page over an input. The period alias required a separate password prompt.
- The preferred theme was changed in the synthetic Windows process. Screenshots show the actual creation dialog, Base Settings, seller defaults, performance editor, seller report, supervisor report, history and dashboard. System-wide DPI and physical keyboard behavior were outside this run.
""")

write("SECURITY_AND_RELIABILITY.md", """# Security and reliability

The release adds no packages, runtime endpoints, authentication service or Excel import. Base Settings and draft naming use the existing local password-file access check. The application reads the password file when access is requested. The installer and portable archive contain the example configuration only. The production preferences, password file and business database stayed local.

Financial data lives in ordinary SQLite files protected by Windows filesystem access. Local backups and XLSX exports have the same need for suitable filesystem access. The installer has no Authenticode signature. The distribution manifest contains SHA-256 checksums.

The migration and installer verification preserved existing stored data. Review migration and test evidence for exact checks. The 1.2.0 scope did not repeat a full advisory audit or packet capture.
""")

write("BUG_FIX_REPORT.md", """# Stabilization findings

| Issue | Effect | Fix and verification |
| --- | --- | --- |
| Product payouts initially conflicted with the existing commission-results subtotal constraint | SQLite rejected finalization when a product reward was positive | Added a dedicated whole-Rial product aggregate column and kept the historic subtotal constraint. ComponentWorkflowTests verifies positive and product-only finalization |
| Existing migration fixtures still described the pre-component schema while starting from the current schema | Legacy restore and migration regressions failed in the transitional suite | Test fixtures remove only the added schema from synthetic legacy data before applying forward migrations |
| Test setup presets could select a payout-affecting reward minimum without input | A user could save a new reward with a threshold of zero without explicitly entering it | New recruitment minima and supervisor multipliers require input. The desktop workflow completes and saves the required settings explicitly |
""")

profile = Path(read(evidence / "profile.txt"))
db = profile / "Data" / "commission.db"
with sqlite3.connect(db.as_uri() + "?mode=ro", uri=True) as connection:
    schema_sql = [x[0] + ";" for x in connection.execute(
        "SELECT sql FROM sqlite_schema WHERE sql IS NOT NULL AND name NOT GLOB 'sqlite_*' ORDER BY type, name")]
write("DATABASE_SCHEMA.sql", "\n\n".join(schema_sql))

source_files = []
for directory in ("src", "tests", "scripts", "installer", "docs"):
    for path in (root / directory).rglob("*"):
        relative = path.relative_to(root)
        if path.is_file() and not any(part in {"bin", "obj", "__pycache__"} for part in relative.parts):
            source_files.append(relative.as_posix())
write("SOURCE_TREE.txt", "\n".join(sorted(source_files)))

shots = sorted((desktop / "screenshots").glob("*.png"))
assert len(shots) >= 9 and all(p.read_bytes().startswith(b"\x89PNG\r\n\x1a\n") for p in shots)
examples = [desktop / "synthetic-seller.xlsx", desktop / "synthetic-supervisor.xlsx"]
for path, label, expected, offset in zip(examples, ("جمع مزایای فروشنده", "جمع پورسانت مسئول فروش"), (16_012_253, 3_000), (1, 8)):
    with ZipFile(path) as book:
        assert book.testzip() is None and "xl/worksheets/sheet1.xml" in book.namelist()
        stylesheet = ET.fromstring(book.read("xl/worksheets/sheet1.xml"))
        assert stylesheet.find(".//{*}sheetView").get("rightToLeft") == "1"
        shared = ET.fromstring(book.read("xl/sharedStrings.xml"))
        strings = ["".join(item.itertext()) for item in shared]
        cells = {cell.get("r"): cell for cell in stylesheet.findall(".//{*}c")}
        row = next(re.search(r"\d+$", key).group() for key, cell in cells.items()
                   if cell.get("t") == "s" and strings[int(cell.find("{*}v").text)] == label)
        assert int(cells[chr(ord("A") + offset) + row].find("{*}v").text) == expected

def sanitize_trx(path):
    # Preserve result XML and replace just machine/profile-specific fields.
    document = ET.parse(path)
    for node in document.iter():
        for name, value in list(node.attrib.items()):
            if name in ("computerName", "runUser"):
                node.set(name, "audit-workstation")
            elif "Users" in value and re.match(r"^[A-Z]:[\\/]", value, re.I):
                node.set(name, value.replace("\\", "/").rsplit("/", 1)[-1])
    return ET.tostring(document.getroot(), encoding="utf-8", xml_declaration=True)

inputs = {
    "docs/" + file.name: file for file in
    (root / "docs" / "ARCHITECTURE.md", root / "docs" / "BUSINESS_RULES.md", root / "docs" / "CHECKLIST.md",
     root / "docs" / "DISTRIBUTION.md", root / "README.md", root / "CHANGELOG.md", root / "AGENTS.md",
     root / "Directory.Packages.props", root / "THIRD_PARTY_NOTICES.md", root / "LICENSE")
}
inputs.update({p.name: p for p in reports.iterdir() if p.is_file()})
inputs.update({"screenshots/" + p.name: p for p in shots})
inputs.update({"examples/" + p.name: p for p in examples})
for file in ("desktop-components.txt", "desktop-reopen.txt"):
    inputs["evidence/" + file] = desktop / file
for file in ("release-proof.json", "DISTRO_VERIFICATION.txt", "GIT-APPROVAL-1.2.0.md", "RELEASE-NOTES.md"):
    inputs["evidence/" + file] = evidence / file
inputs["evidence/performance.json"] = evidence / "bench" / "performance.json"
inputs["evidence/SHA256SUMS.txt"] = artifacts / "SHA256SUMS.txt"

temp = archive.with_suffix(".zip.tmp")
with ZipFile(temp, "w", ZIP_DEFLATED) as output:
    for name, file in inputs.items():
        output.write(file, name)
    for result in raw_results:
        output.writestr("test-results/" + result.name, sanitize_trx(result))
with ZipFile(temp) as verified:
    assert verified.testzip() is None and len(verified.namelist()) == len(inputs) + len(raw_results)
    assert not any(Path(path).suffix in (".db", ".log", ".exe", ".pfx") or Path(path).name == "security.json"
                   for path in verified.namelist())
temp.replace(archive)
print(f"Verified {len(inputs) + len(raw_results)} entries in {archive.name}.")
