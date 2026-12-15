"""Launch the published WPF app on a separate invisible Win32 desktop."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import os
from pathlib import Path
import secrets
import subprocess

parser = argparse.ArgumentParser()
parser.add_argument("exe", type=Path)
parser.add_argument("hook", type=Path)
parser.add_argument("evidence", type=Path)
parser.add_argument("profile", type=Path)
parser.add_argument("--reopen", action="store_true")
parser.add_argument("--edition", choices=("Persian", "International"), default="International")
parser.add_argument("--mode", choices=("components", "period-settings", "level-management", "seller-defaults"), default="components")
args = parser.parse_args()
profile = args.profile.resolve()
prefix = "CMEN-" if args.edition == "International" else "CM-"
from uuid import UUID
try:
    token = profile.name.removeprefix(prefix)
    if not profile.name.startswith(prefix) or UUID(hex=token).hex != token or profile.parent != Path(os.environ["TEMP"]).resolve():
        raise ValueError(token)
except ValueError:
    raise SystemExit(f"Supply a unique {prefix}<GUID> profile inside TEMP.")
profile.mkdir(exist_ok=args.reopen)
output = args.evidence.resolve()
output.mkdir(exist_ok=True, parents=True)
import json
config = profile / ("Settings/security.json" if args.edition == "International" else "security.json")
if args.reopen:
    check = json.loads(config.read_text(encoding="utf-8"))
    password = check["baseSettingsPassword"]
else:
    password = secrets.token_urlsafe(18)
    if args.edition == "Persian":
        config.write_text(json.dumps({"baseSettingsPassword": password}), encoding="utf-8")
os.environ["COMMISSIONMANAGER_TEST_PROFILE"] = str(profile)
os.environ["COMMISSIONMANAGER_WPF_EVIDENCE"] = str(output)
os.environ["DOTNET_STARTUP_HOOKS"] = str(args.hook.resolve())
os.environ["CMEN_SYNTHETIC_PASSWORD"] = password
if args.mode == "seller-defaults":
    mode = "seller-defaults-reopen" if args.reopen else args.mode
    if args.edition == "International" and not args.reopen:
        config.parent.mkdir()
        config.write_text(json.dumps({"baseSettingsPassword": password}), encoding="utf-8")
        usd = {"Code": "USD", "Name": "US Dollar", "Symbol": "$", "Decimals": 2}
        (config.parent / "currency.json").write_text(json.dumps({"Default": usd, "Definitions": [usd]}), encoding="utf-8")
elif args.edition == "International":
    mode = "english-reopen" if args.reopen else "english-desktop"
else:
    mode = {"components": "components-reopen", "period-settings": "period-reopen",
            "level-management": "reopen"}[args.mode] if args.reopen else args.mode
os.environ["COMMISSIONMANAGER_WPF_MODE"] = mode

class STARTUPINFO(c.Structure):
    _fields_ = [("cb", w.DWORD), ("reserved", w.LPWSTR), ("desktop", w.LPWSTR), ("title", w.LPWSTR),
                ("x", w.DWORD), ("y", w.DWORD), ("width", w.DWORD), ("height", w.DWORD),
                ("cx", w.DWORD), ("cy", w.DWORD), ("fill", w.DWORD), ("flags", w.DWORD),
                ("showWindow", w.WORD), ("reserved2", w.WORD), ("data", c.c_void_p),
                ("stdIn", w.HANDLE), ("stdOut", w.HANDLE), ("stdErr", w.HANDLE)]
class PROCESS(c.Structure):
    _fields_ = [("process", w.HANDLE), ("thread", w.HANDLE), ("id", w.DWORD), ("threadId", w.DWORD)]

user = c.WinDLL("user32", use_last_error=True)
kernel = c.WinDLL("kernel32", use_last_error=True)
user.CreateDesktopW.argtypes = [w.LPCWSTR, w.LPCWSTR, c.c_void_p, w.DWORD, w.DWORD, c.c_void_p]
user.CreateDesktopW.restype = w.HANDLE
user.CloseDesktop.argtypes = [w.HANDLE]
kernel.CreateProcessW.argtypes = [w.LPCWSTR, w.LPWSTR, c.c_void_p, c.c_void_p, w.BOOL, w.DWORD,
                                  c.c_void_p, w.LPCWSTR, c.POINTER(STARTUPINFO), c.POINTER(PROCESS)]
kernel.WaitForSingleObject.argtypes = [w.HANDLE, w.DWORD]
kernel.WaitForSingleObject.restype = w.DWORD
kernel.GetExitCodeProcess.argtypes = [w.HANDLE, c.POINTER(w.DWORD)]
kernel.TerminateProcess.argtypes = [w.HANDLE, w.UINT]
kernel.CloseHandle.argtypes = [w.HANDLE]

name = "CommissionManager-audit-" + secrets.token_hex(8)
desktop = user.CreateDesktopW(name, None, None, 0, 0xF01FF, None)
if not desktop:
    raise c.WinError(c.get_last_error())
process = PROCESS()
startup = STARTUPINFO()
startup.cb = c.sizeof(STARTUPINFO)
startup.desktop = "WinSta0\\" + name
try:
    exe = args.exe.resolve()
    command = c.create_unicode_buffer(subprocess.list2cmdline([str(exe), "--isolated-verification"]))
    if not kernel.CreateProcessW(str(exe), command, None, None, False, 0, None, str(exe.parent),
                                 c.byref(startup), c.byref(process)):
        raise c.WinError(c.get_last_error())
    if kernel.WaitForSingleObject(process.process, 180_000) == 0x102:
        kernel.TerminateProcess(process.process, 124)
        raise TimeoutError("The isolated desktop application did not exit.")
    status = w.DWORD()
    if not kernel.GetExitCodeProcess(process.process, c.byref(status)):
        raise c.WinError(c.get_last_error())
    raise SystemExit(status.value)
finally:
    for handle in (process.process, process.thread):
        if handle:
            kernel.CloseHandle(handle)
    user.CloseDesktop(desktop)
