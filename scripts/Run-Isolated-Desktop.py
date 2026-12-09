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
args = parser.parse_args()
profile = args.profile.resolve()
if profile.parent != Path(os.environ["TEMP"]).resolve() or not profile.name.startswith("CMEN-"):
    raise SystemExit("Supply a unique CMEN-<GUID> profile inside TEMP.")
profile.mkdir(exist_ok=args.reopen)
output = args.evidence.resolve()
output.mkdir(exist_ok=True, parents=True)
if args.reopen:
    import json
    check = json.loads((profile / "Settings/security.json").read_text(encoding="utf-8"))
    password = check["baseSettingsPassword"]
else:
    password = secrets.token_urlsafe(18)
os.environ["COMMISSIONMANAGER_TEST_PROFILE"] = str(profile)
os.environ["COMMISSIONMANAGER_WPF_EVIDENCE"] = str(output)
os.environ["DOTNET_STARTUP_HOOKS"] = str(args.hook.resolve())
os.environ["CMEN_SYNTHETIC_PASSWORD"] = password
os.environ["COMMISSIONMANAGER_WPF_MODE"] = "english-reopen" if args.reopen else "english-desktop"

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

name = "CMEN-audit-" + secrets.token_hex(8)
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
    if kernel.WaitForSingleObject(process.process, 95_000) == 0x102:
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
