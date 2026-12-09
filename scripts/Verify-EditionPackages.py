"""Verify manifests, staged payloads and optional extracted installers without running the apps."""
from argparse import ArgumentParser
from hashlib import file_digest, sha256
from json import loads
from pathlib import Path
import re
from zipfile import ZipFile


def digest(path):
    with path.open("rb") as stream:
        return file_digest(stream, "sha256").hexdigest()


def members(directory):
    return {path.relative_to(directory).as_posix(): path for path in directory.rglob("*") if path.is_file()}


parser = ArgumentParser(description=__doc__)
parser.add_argument("distribution", type=Path)
parser.add_argument("--extracted", type=Path, help="Directory containing Persian/{app} and English/{app} installer payloads")
args = parser.parse_args()
distribution = args.distribution
checklist = dict(reversed(line.split()) for line in
                 (distribution / "SHA256SUMS.txt").read_text(encoding="utf-8-sig").splitlines())
expected = {f"CommissionManager-{edition}{setup}-win-x64.{extension}"
            for edition in ("Persian", "English") for setup, extension in (("", "zip"), ("-Setup", "exe"))}
assert set(checklist) == expected, "Release must contain four independently checksummed packages"
for name, checksum in checklist.items():
    assert digest(distribution / name) == checksum, f"SHA-256 mismatch: {name}"

for edition in ("Persian", "English"):
    stage = members(distribution / f"app-{edition}")
    with ZipFile(distribution / f"CommissionManager-{edition}-win-x64.zip") as package:
        names = [name for name in package.namelist() if not name.endswith("/")]
        assert len(names) == len(set(names)) and set(names) == set(stage)
        assert package.testzip() is None
        assert loads(package.read("security.example.json")) == {"baseSettingsPassword": ""}
        assert {"LICENSE", "CommissionManager.App.exe", "coreclr.dll", "hostfxr.dll",
                "ThirdPartyNotices/PACKAGES.md", "ThirdPartyNotices/Upstream/Windows-SDK.txt"} <= set(names)
        for name in names:
            assert not re.search(r"(^|/)(security|currency|settings)[.]json$|[.](db([^-]*-.*)?|sqlite3?|xlsx?|log|lnk|pfx|pdb)$", name, re.I), name
            payload = package.read(name)
            assert not payload.startswith(b"SQLite format 3\0"), name
            assert digest(stage[name]) == sha256(payload).hexdigest(), name
    if args.extracted:
        extracted = args.extracted / edition
        installed = members(extracted / "{app}")
        assert set(stage) == set(installed), f"{edition}: installer files differ from the published stage"
        assert all(digest(stage[name]) == digest(installed[name]) for name in stage)
        iss = extracted.joinpath("install_script.iss").read_text(encoding="utf-8-sig")
        guid, folder, title, mutex = {
            "Persian": ("B0FBD05A-24CF-4510-AB67-9A800E5761CF", "CommissionManager",
                        "Commission Manager", r"Local\CommissionManager.Desktop"),
            "English": ("2EA384D6-84FD-457C-9261-12917C1C4CF8", "CommissionManager-English",
                        "Commission Manager — International Edition", r"Local\CommissionManager.English.Desktop")
        }[edition]
        headers = set(iss.splitlines())
        assert f"AppId={{{{{guid}}}" in headers
        assert r"DefaultDirName={localappdata}\Programs" + chr(92) + folder in headers
        assert f"AppMutex={mutex}" in headers
        assert f"AppName={title}" in headers
        assert "PrivilegesRequired=lowest" in headers and "ArchitecturesAllowed=x64compatible" in headers
        assert "[UninstallDelete]" not in headers
        assert any(line.startswith('Name: "{autoprograms}\\' + title + '";') for line in headers)
    print(f"{edition}: verified {len(stage)} portable payload files" +
          (" and matching installer payload" if args.extracted else ""))
assert digest(distribution / "app-Persian/CommissionManager.Domain.dll") != digest(
    distribution / "app-English/CommissionManager.Domain.dll")
print("Four release asset hashes match; packaged editions contain different domain builds.")

