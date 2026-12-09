"""Package International Edition evidence using an explicit publication-safe allowlist."""
import json
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parents[1]
verification = root / "artifacts/verification"
desktop = verification / "published-desktop"
distribution = root / "artifacts/distribution/english"
archive = distribution / "CommissionManager-English-Audit.zip"

tests = sorted((verification / "release-tests").glob("*.trx"))
assert len(tests) == 2
assert sum(int(ET.parse(path).find(".//{*}Counters").get("passed")) for path in tests) == 112
screens = sorted((desktop / "screenshots").glob("*.png"))
assert len(screens) >= 10
for screen in screens:
    assert screen.read_bytes().startswith(b"\x89PNG\r\n\x1a\n")
sample_files = list(desktop.glob("synthetic-*.xlsx"))
assert len(sample_files) == 2
for sample in sample_files:
    with ZipFile(sample) as book:
        assert book.testzip() is None
        view = ET.fromstring(book.read("xl/worksheets/sheet1.xml")).find(".//{*}sheetView")
        assert view.get("rightToLeft", "0") in ("0", "false")
bench = verification / "benchmark/performance.json"
measurements = json.loads(bench.read_text(encoding="utf-8-sig"))
assert {x["count"] for x in measurements if x["operation"] == "dataset"} == {20, 100, 500}

def sanitize_trx(path):
    result = ET.parse(path)
    for element in result.iter():
        for name, value in list(element.attrib.items()):
            if name in ("computerName", "runUser"):
                element.set(name, "isolated-verification")
            elif "\\Users\\" in value:
                element.set(name, value.replace("\\", "/").rsplit("/", 1)[-1])
    return ET.tostring(result.getroot(), encoding="utf-8", xml_declaration=True)

with ZipFile(archive, "w", ZIP_DEFLATED) as package:
    for doc in ["ARCHITECTURE.md", "BUSINESS_RULES.md", "CURRENCIES.md", "DISTRIBUTION.md"]:
        package.write(root / "docs" / doc, "docs/" + doc)
    for doc in ["README.md", "CHANGELOG.md", "THIRD_PARTY_NOTICES.md", "LICENSE"]:
        package.write(root / doc, "docs/" + doc)
    for report in ["VERIFICATION-EN.md", "production-preservation.txt", "installer-isolation.txt"]:
        package.write(verification / report, "verification/" + report)
    for report in ["desktop-tested.txt", "desktop-reopened.txt"]:
        package.write(desktop / report, "desktop/" + report)
    for sample in sample_files:
        package.write(sample, "samples/" + sample.name)
    for screen in screens:
        package.write(screen, "screenshots/" + screen.name)
    for test in tests:
        package.writestr("tests/" + test.name, sanitize_trx(test))
    package.write(bench, "benchmark/performance.json")
    package.write(distribution / "SHA256SUMS-English.txt", "verification/SHA256SUMS-English.txt")
with ZipFile(archive) as package:
    assert package.testzip() is None
    assert not any(Path(name).suffix in {".db", ".log"} or Path(name).name in {"settings.json", "security.json"}
                   for name in package.namelist())
    print(f"Verified {len(package.namelist())} English audit entries.")
