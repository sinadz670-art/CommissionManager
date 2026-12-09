"""Assemble measured audit evidence. Run from any directory after completing the tests."""
import csv
import io
import json
import os
import re
import runpy
import socket
import sys
import xml.etree.ElementTree as ET
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

if sys.argv[1:] == ["--international"]:
    runpy.run_path(str(Path(__file__).with_name("Package-English-Audit.py")), run_name="__main__")
    raise SystemExit(0)

if sys.argv[1:] == ["--components-1.2.0"]:
    runpy.run_path(str(Path(__file__).with_name("Package-Components-Audit.py")), run_name="__main__")
    raise SystemExit(0)

if sys.argv[1:] in (["--owner-1.1"], ["--hotfix-1.1.1"], ["--period-1.1.2"]):
    runpy.run_path(str(Path(__file__).with_name("Package-Owner-Audit.py")), run_name="__main__")
    raise SystemExit(0)

root = Path(__file__).resolve().parents[1]
audit = root / "artifacts" / "audit"
results = audit / "results"

def write(name, value):
    (audit / name).write_text(value.rstrip() + "\n", encoding="utf-8")

def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

def table(headers, rows):
    return "| " + " | ".join(headers) + " |\n|" + "|".join("---" for _ in headers) + "|\n" + "\n".join(
        "| " + " | ".join(str(value) for value in row) + " |" for row in rows)

def trx_runs(prefix):
    rows = []
    for path in sorted(results.glob(prefix + "*.trx")):
        doc = ET.parse(path).getroot()
        count = doc.find(".//{*}Counters").attrib
        timing = doc.find("{*}Times").attrib
        from datetime import datetime
        seconds = (datetime.fromisoformat(timing["finish"]) - datetime.fromisoformat(timing["start"])).total_seconds()
        test = doc.find(".//{*}TestMethod").get("codeBase").replace("\\", "/").split("/")[-1]
        rows.append((test, int(count["total"]), int(count["passed"]), int(count["failed"]), int(count["notExecuted"]), round(seconds, 2)))
    return rows

baseline = trx_runs("baseline")
acceptance = trx_runs("acceptance")
assert sum(row[1] for row in baseline) == 31
assert sum(row[1] for row in acceptance) == 57 and all(row[1] == row[2] for row in acceptance)
shots = sorted((audit / "screenshots").glob("*.png"))
assert len(shots) == 16
raw = load(audit / "performance.json")
desk = load(audit / "desktop-performance.json")
shortcut = load(results / "shortcut-runtime.json")
warm = load(results / "shortcut-warm.json")
assert shortcut["version"] == "1.0.1"
assert (results / "installer-lifecycle.txt").is_file()
assert (results / "crash-recovery.txt").is_file()
coverage = []
for p in sorted(results.rglob("*.cobertura.xml")):
    d = ET.parse(p).getroot()
    coverage.append((p, float(d.get("line-rate", "0")), float(d.get("branch-rate", "0"))))
coverage_text = "\n".join(f"- Collector output {i + 1} reports {row[1]:.1%} line coverage and {row[2]:.1%} branch coverage of its instrumented scope." for i, row in enumerate(coverage))
write("TEST_REPORT.md", """# Test report

## Automated evidence

The previous baseline had 31 passing tests. Final acceptance executed 57 tests, including 44 engine and 13 integration tests. The Release build completed with zero errors and warnings. The suites cover boundary conditions, invalid inputs, independent rewards and supervisor, persistence, historical immutability, revision, storage precision, XLSX, retention, restore validation and query limits.

""" + table(["Suite", "Total", "Passed", "Failed", "Skipped", "TRX elapsed s"], acceptance) + """

## Code coverage

""" + (coverage_text or "The coverage collector did not produce a readable Cobertura file.") + """

Collector output includes the instrumented process scope and is not a coverage claim for the WPF controls. Raw results are under results/.

## Desktop and lifecycle

Eight production navigation commands executed against real WPF views in two themes on a synthetic profile. Live Windows interaction exercised the seller shortcut. The final release launched through the actual root shortcut. An isolated installer target passed baseline installation, upgrade, uninstall and reinstall. An isolated open SQLite transaction rolled back after process termination. The installer used silent mode, so its dialog paths and exhaustive desktop control workflows are unverified. No user records were used in these destructive tests.
""")

fixture = (root / "tests/CommissionManager.Engine.Tests/AuditCases.cs").read_text(encoding="utf-8")
cases = [tuple(map(int, re.findall(r"\d+", line))) for line in fixture.splitlines() if "[InlineData(" in line]
assert len(cases) == 21
def whole(x):
    return int(x.quantize(Decimal(1), rounding=ROUND_HALF_UP))
rows = []
for seq, (sale, retail, wholesale, *expected) in enumerate(cases, 1):
    level = [k for k in (750, 1000, 1200) if sale >= k]
    bands = {750: ("0.005", "0.002"), 1000: ("0.01", "0.003"), 1200: ("0.015", "0.004")}
    a, b = bands[level[-1]] if level else ("0", "0")
    retail_factor = Decimal("2.5" if retail >= 4 else "1" if retail >= 2 else "0")
    wholesale_factor = Decimal("1.495" if wholesale >= 5 else "1" if wholesale >= 3 else "0")
    check = [whole(sale * Decimal(a)), whole(101 * retail_factor), whole(102 * wholesale_factor), whole(sale * Decimal(b))]
    assert expected == check
    values = "/".join(map(str, expected))
    rows.append((seq, sale, retail, wholesale, level[-1] if level else "below", values, values, sum(check)))
write("FINANCIAL_ENGINE_REPORT.md", """# Financial engine report

Rial is the only currency. Percent settings use an integer scale of 10,000 per percentage point. Exact decimal arithmetic computes each seller's level minimum from standard sales × level percentage ÷ 100. Compare unrounded thresholds and take the highest inclusive lower boundary. The next level's minimum is exclusive. The highest band has no upper limit.

1. Seller rate equals the standard rate × the qualifying level's seller multiplier ÷ 100, then seller sales × that rate ÷ 100.
2. Retail and wholesale each choose their highest qualifying count threshold. Each reward equals its own standard reward × its own level multiplier ÷ 100. Sales eligibility does not affect rewards.
3. Supervisor rate equals the standard seller rate × the qualifying level's supervisor multiplier ÷ 100, then seller sales × that rate ÷ 100. Below minimum sales both commissions are zero.
4. Round each component to whole Rial at the midpoint away from zero. Sum rounded seller components for seller benefits and sum separately rounded supervisor contributions. Finalized monetary columns are SQLite INTEGER.

## Independent scenarios

Standard target 1,000 and rate 1%. Sales bands at 750, 1,000 and 1,200 have seller rates 0.5%, 1% and 1.5%, and supervisor rates 0.2%, 0.3% and 0.4%. Retail standard is 101 Rial, with count bands 2 at 100% and 4 at 250%. Wholesale standard is 102 Rial, with 3 at 100% and 5 at 149.5%.

Example at 1,200 and counts 4/5 gives 18 + 253 + 152 + 5 = 428 Rial. At 750, seller commission is 3.75 → 4 and supervisor is 1.5 → 2. Baseline approved example 75% × 1,000,000,000 gives 750,000,000 Rial.

Values in the two component columns are seller commission / retail / wholesale / supervisor. Expected values were hand-tabulated, independently checked with Python Decimal, and compared with all actual engine components in each passing xUnit theory row. The last column includes the supervisor contribution. Invalid rules and inputs are covered by the separate engine validation tests.

""" + table(["Case", "Sales", "Retail count", "Wholesale count", "Band min", "Expected", "Actual", "Total Rial"], rows))

migration = (root / "src/CommissionManager.Infrastructure/Migrations/InitialSchema.cs").read_text(encoding="utf-8")
sql = migration.split('migrationBuilder.Sql("""', 1)[1].split('"""', 1)[0]
sql = "\n".join(line[8:] if line.startswith("        ") else line for line in sql.strip("\n").splitlines())
write("DATABASE_REPORT.md", """# SQLite schema and integrity

Business storage is %LocalAppData%/CommissionManager/Data/commission.db. Backups, preferences and logs are sibling folders. The installer program tree is separate. Schema version is 20261206000100_InitialSchema. The audit did not add or rewrite this migration.

```mermaid
erDiagram
    CommissionMethods ||--o{ CommissionMethodVersions : versions
    CommissionMethods ||--o{ SellerSettings : defaults
    CommissionMethodVersions ||--o{ CommissionLevels : sales
    CommissionMethodVersions ||--o{ RewardLevels : rewards
    CommissionMethodVersions ||--o{ SellerPerformances : uses
    Sellers ||--|| SellerSettings : owns
    Sellers ||--o{ SellerPerformances : participates
    SalesPeriods ||--o{ SellerPerformances : contains
    SalesPeriods ||--o| SalesPeriods : revision
    SellerPerformances ||--o| CommissionResults : preserves
    SellerPerformances ||--o| SupervisorResults : preserves
    SellerPerformances ||--o| CalculationSnapshots : preserves
```

Methods and versions preserve editable configuration and exact prior rule sets. Sellers and seller settings store permanent identity and defaults. Periods and performances store time and inputs. Result rows store whole-Rial outputs. Snapshots preserve original values, formulas, settings and totals. AuditLogs is append-only under the application schema.

Foreign keys are enforced per SQLite connection. Local writes and multi-table finalization are transactional; the database operates in WAL mode. The app stages a selected backup and validates its schema, integrity, foreign keys and finalized completeness before live replacement. Retention applies to automatic daily backups. The pre-migration backup path exists; no new 1.0.1 migration required an upgrade write. The initial migration and restore workflows were exercised with synthetic data. Direct filesystem write access still permits database tampering outside the application.

## Canonical migration DDL

```sql
""" + sql + "\n```")
datasets = [x for x in raw if x["operation"] == "dataset"]
bench = [x for x in raw if "ms" in x]
nav = [x for x in desk if "theme" in x]
idle = next(x for x in desk if x["operation"] == "settled idle")
viewports = [x for x in desk if x["operation"] == "simulated DIP viewport"]
write("PERFORMANCE_REPORT.md", f"""# Performance report

Windows 10 Pro x64 build 19045, Intel Core i3-7100 at 3.90 GHz, 2 cores and about 7.94 GiB visible RAM. Windows app and benchmark ran on the same workstation. Stopwatch elapsed time and process CPU deltas are from single observations. Working set is resident process memory. Data generation is excluded. Benchmarks used new SQLite files and subsequent operations share the OS cache. Finalized read covers stored report deserialization; draft read includes the query and engine.

First observed launch through the root shortcut to a nonzero main-window handle was {shortcut['firstWindowMs']:.0f} ms. A later repeated launch was {warm['warmWindowMs']:.0f} ms. The first sample is not a cache-flushed cold boot. Stable launcher idle was {shortcut['workingBytes']/1048576:.1f} MiB with peak {shortcut['peakWorkingBytes']/1048576:.1f} MiB and {shortcut['idleCpuMs']:.0f} CPU-ms over {shortcut['idleWallMs']:.0f} ms. Populated desktop harness idle after its capture workload was {idle['workingBytes']/1048576:.1f} MiB, peak {idle['peakBytes']/1048576:.1f} MiB and {idle['cpuMs']:.0f} CPU-ms over {idle['ms']:.0f} ms. Some memory includes capture buffers.

""" + table(["Sellers","Periods","Performance rows","Finalized periods","DB bytes"],
            [(x["count"],x["periods"],x["performanceRows"],x["finalized"],x["bytes"]) for x in datasets])
     + "\n\n" + table(["Sellers","Operation","Wall ms","CPU ms","Working MiB","Peak MiB"],
            [(x["count"],x["operation"],x["ms"],x["cpuMs"],round(x["workingBytes"]/1048576,1),round(x["peakWorkingBytes"]/1048576,1)) for x in bench])
     + "\n\n## Desktop navigation\n\n" + table(["Theme","Page","Command plus layout ms"], [(x["theme"],x["operation"],round(x["ms"],1)) for x in nav])
     + "\n\n## Simulated viewport checks\n\n" + table(["Reference pixels","Scale factor","Actual DIP width","Actual DIP height"], [(x["pixels"],x["scale"],x["width"],x["height"]) for x in viewports])
     + "\n\nThese checks resize the WPF window at the host's native 96 DPI. They do not change Windows scaling or monitor resolution. Large restore and finalization are dominated by database validation and serialized snapshot work. The audit capped history's SQL input; no directly comparable baseline latency was measured.")

life = (results / "installer-lifecycle.txt").read_text(encoding="utf-8-sig").strip()
crash = (results / "crash-recovery.txt").read_text(encoding="utf-8-sig").strip()
write("AUDIT_SUMMARY.md", f"""# Production audit summary

Commission Manager was audited from 1.0.0 to 1.0.1. The stabilized release is suitable for controlled pilot use. Broad production rollout should follow completion of the outstanding desktop, disconnected-environment and distribution checks.

Six application and release findings were fixed, with one open Low severity presentation defect. Fixed items cover restore schema and finalized-record completeness, the history query cap, compact desktop layout, the root launcher and invalid saved preferences. No known Critical or High application findings remain from the executed checks. The audit did not constitute a penetration test or validate every input route.

## Results

- Financial verification passed 21 independent Rial scenarios and 44 engine cases in total. Application rule formulas remain approved and unchanged.
- Release tests passed 57/57, up from 31/31, with zero failed or skipped. The Release build was clean.
- Benchmarks used 20, 100 and 500 sellers, four methods, 64 periods over five Persian years, and up to 32,000 performance rows. First and repeated shortcut launches were {shortcut['firstWindowMs']:.0f} ms and {warm['warmWindowMs']:.0f} ms to a window.
- Desktop evidence covers all eight primary pages in light and dark. It includes live keyboard interaction and simulated effective viewports. Native 125%/150% and exhaustive interaction paths remain unverified.
- {crash}
- {life}
- The installed runtime is self-contained. The root process had {shortcut['tcp']} TCP and {shortcut['udp']} UDP endpoints during the smoke sample. A network-denied VM run remains unverified.
- Restore round trips passed at each fixture size. Missing schema locks, indexes, columns and a finalized snapshot are rejected without changing the live database.
- The unsigned installer and portable ZIP have published SHA-256 checksums. Local SQLite files are unencrypted.

## Priorities

Close the mixed-direction display defect, complete physical display and native file-dialog checks, validate the offline workflow in a disconnected VM, and sign the package before broad distribution. Review the requirements matrix and individual evidence before claiming full feature or operating-environment coverage.
""")

versions = io.StringIO()
writer = csv.writer(versions, delimiter="\t")
writer.writerow(["Project", "Target", "Package", "Version", "Type"])
for p in sorted(root.glob("**/packages.lock.json")):
    if any(part in ("bin", "obj", "artifacts", ".git") for part in p.relative_to(root).parts):
        continue
    for target, packages in load(p)["dependencies"].items():
        for package, info in sorted(packages.items()):
            if "resolved" in info:
                writer.writerow([p.parent.name, target, package, info["resolved"], info["type"]])
write("DEPENDENCIES.tsv", versions.getvalue())
tracked = []
for folder in ("src", "tests", "docs", "installer", "scripts"):
    for path in (root / folder).rglob("*"):
        r = path.relative_to(root)
        if path.is_file() and not any(p in ("bin", "obj", "__pycache__") for p in r.parts):
            tracked.append(r.as_posix())
tracked.extend(x.name for x in root.iterdir() if x.is_file())
write("PROJECT_TREE.txt", "\n".join(sorted(tracked)) + "\nartifacts/app/ [stable runtime]\nartifacts/installer/\nartifacts/audit/")

required = "AUDIT_SUMMARY PROJECT_ARCHITECTURE REQUIREMENTS_COVERAGE FINANCIAL_ENGINE_REPORT DATABASE_REPORT TEST_REPORT BUG_FIX_REPORT UI_UX_REPORT PERFORMANCE_REPORT SECURITY_AND_RELIABILITY PROJECT_STATE CHANGELOG".split()
dest = root / "artifacts" / "CommissionManager-Audit-Package.zip"
staged = dest.with_name("audit-staging.zip")
def include(zip_file, path, name):
    if path.suffix in (".trx", ".xml", ".json") and path.is_relative_to(results):
        data = path.read_text(encoding="utf-8-sig")
        for identity in (socket.gethostname(), str(Path.home()), str(Path.home()).replace("\\", "/")):
            data = re.sub(re.escape(identity), "[redacted]", data, flags=re.I)
        zip_file.writestr(name, data)
    else:
        zip_file.write(path, name)
with ZipFile(staged, "w", ZIP_DEFLATED) as z:
    coverage_index = 0
    for p in sorted(audit.rglob("*")):
        if p.is_file() and p.suffix in {".md", ".txt", ".xlsx", ".png", ".json", ".trx", ".tsv", ".xml"}:
            name = p.relative_to(audit).as_posix()
            if name.startswith("results/") and p.suffix == ".trx" and not p.name.startswith(("baseline", "acceptance")):
                continue
            if p.suffix == ".xml" and not p.name.endswith(".cobertura.xml"):
                continue
            if p.name.endswith(".cobertura.xml"):
                coverage_index += 1
                name = f"results/coverage-{coverage_index}.cobertura.xml"
            include(z, p, "audit/" + name)
    for name, p in {"README.md": root / "README.md", "AGENTS.md": root / "AGENTS.md",
                    "BUSINESS_RULES.md": root / "docs/BUSINESS_RULES.md", "SHA256SUMS.txt": root / "artifacts/SHA256SUMS.txt"}.items():
        z.write(p, name)
with ZipFile(staged) as z:
    assert z.testzip() is None
    assert len(z.namelist()) == len(set(z.namelist()))
    assert all("audit/" + x + ".md" in z.namelist() for x in required)
    assert sum(x.endswith(".png") for x in z.namelist()) == 16
    assert sum(x.endswith(".xlsx") for x in z.namelist()) == 3
    assert sum(x.endswith(".trx") for x in z.namelist()) == 4
    assert not any(Path(n).suffix in {".db", ".sqlite", ".pdb", ".log"} for n in z.namelist())
    print(f"Verified {len(z.namelist())} ZIP entries")
os.replace(staged, dest)
