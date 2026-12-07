"""Package the 1.1 owner verification and earlier visual baseline without local business data."""
import json
import re
import socket
import sys
import os
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
audit = root / "artifacts/audit"
owner = audit / "ui-1.1"
hotfix = audit / "hotfix-1.1.1"
period = audit / "period-1.1.2"
include_period = sys.argv[1:] == ["--period-1.1.2"]
include_hotfix = sys.argv[1:] == ["--hotfix-1.1.1"] or include_period
evidence = owner / "results"
if include_period:
    test_files = sorted((period / "test-results").glob("period-1.1.2*.trx"))
elif include_hotfix:
    test_files = sorted((hotfix / "test-results").glob("hotfix-1.1.1*.trx"))
else:
    test_files = sorted((owner / "final-results").glob("acceptance-1.1*.trx"))
tests = []
for path in test_files:
    c = ET.parse(path).getroot().find(".//{*}Counters").attrib
    tests.append({key: int(c[key]) for key in ("total", "passed", "failed", "notExecuted")})
assert len(tests) == 2 and all(t["total"] > 0 for t in tests)
summary = {k: sum(t[k] for t in tests) for k in tests[0]}
assert summary["total"] == summary["passed"] and summary["failed"] == summary["notExecuted"] == 0
summary_folder = period if include_period else hotfix if include_hotfix else evidence
(summary_folder / "test-summary.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")

before = sorted((audit / "screenshots").glob("*.png"))
after = sorted((owner / "screenshots").glob("*.png"))
assert len(before) == 16 and len(after) == 21
assert (evidence / "reset-verification.json").is_file()
assert (owner / "password-verification.txt").is_file()

def write_evidence(z, path, name):
    text = path.read_text(encoding="utf-8-sig")
    for identity in (socket.gethostname(), str(Path.home()), Path.home().as_posix()):
        text = re.sub(re.escape(identity), "[redacted]", text, flags=re.I)
    z.writestr(name, text)

target = root / "artifacts/CommissionManager-Audit-Package.zip"
staged = target.with_name("CommissionManager-Audit-Package-staging.zip")
with ZipFile(staged, "w", ZIP_DEFLATED) as z:
    for name in ("README.md", "AGENTS.md", "docs/BUSINESS_RULES.md", "docs/CHECKLIST.md", "artifacts/SHA256SUMS.txt"):
        z.write(root / name, Path(name).name)
    for name in ("AUDIT_SUMMARY.md", "CHANGELOG.md", "PROJECT_STATE.md", "PROJECT_ARCHITECTURE.md",
                 "REQUIREMENTS_COVERAGE.md", "FINANCIAL_ENGINE_REPORT.md", "DATABASE_REPORT.md",
                 "TEST_REPORT.md", "BUG_FIX_REPORT.md", "UI_UX_REPORT.md", "PERFORMANCE_REPORT.md",
                 "SECURITY_AND_RELIABILITY.md", "DEPENDENCIES.tsv", "PROJECT_TREE.txt"):
        z.write(audit / name, "audit/" + name)
    for files, folder in ((before, "before-1.0.1"), (after, "after-1.1.0")):
        for p in files:
            z.write(p, f"screenshots/{folder}/{p.name}")
    for p in sorted(owner.iterdir()):
        if p.suffix in {".md", ".txt", ".json", ".xlsx"}:
            z.write(p, "owner-verification/" + p.name)
    for p in sorted(evidence.glob("*.json")) + sorted(evidence.glob("*.txt")) + test_files:
        write_evidence(z, p, "results/" + p.name)
    if include_hotfix:
        required = {"CRASH_HOTFIX_REPORT.md", "baseline-stack.txt", "wpf-regression.txt", "published-restart.txt",
                    "production-preservation.json", "release-verification.json", "desktop-input.txt", "dispatcher-fault.txt"}
        assert required <= {p.name for p in hotfix.iterdir() if p.is_file()}
        for p in sorted(hotfix.iterdir()):
            if p.suffix in {".md", ".txt", ".json"}:
                write_evidence(z, p, "hotfix/" + p.name)
        images = sorted((hotfix / "screenshots").glob("*.png"))
        assert {"level-hotfix-light.png", "level-hotfix-dark.png"} <= {p.name for p in images}
        for p in images:
            z.write(p, "screenshots/hotfix-1.1.1/" + p.name)
    if include_period:
        for name in ("PERIOD_SETTINGS_REPORT.md", "period-timings.json", "published-period-settings.txt",
                     "published-restart.txt", "production-preservation.json", "release-verification.json",
                     "test-summary.json", "workbook-verification.json"):
            write_evidence(z, period / name, "audit/period-1.1.2/" + name)
        z.write(period / "assigned-period-synthetic.xlsx", "audit/period-1.1.2/assigned-period-synthetic.xlsx")
        z.write(period / "screenshots/period-assigned-settings.png", "screenshots/period-1.1.2/period-assigned-settings.png")
with ZipFile(staged) as z:
    names = z.namelist()
    assert z.testzip() is None and len(names) == len(set(names))
    assert not any("pre-reset" in n or Path(n).suffix in (".db", ".log", ".pdb") or Path(n).name == "security.json" for n in names)
    assert "owner-verification/seller-1.1-synthetic.xlsx" in names
    assert {n for n in names if n.endswith(".trx")} == {"results/" + p.name for p in test_files}
    print(f"Verified {len(names)} audit ZIP entries, {len(before)} before and {len(after)} after screenshots, {summary['passed']} tests.")
os.replace(staged, target)
