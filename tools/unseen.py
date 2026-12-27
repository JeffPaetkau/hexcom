"""Runs a program on a Windows desktop of its own that is never shown: no window, no taskbar button, no stolen focus, and the graphics card draws as usual.
usage: python -I tools/unseen.py <seconds> <program> [arguments]      its output goes where this one's goes; the exit code is its own, 124 when time ran out"""
import ctypes, subprocess, sys
from ctypes import wintypes as w
user, kern = ctypes.WinDLL('user32', use_last_error=True), ctypes.WinDLL('kernel32', use_last_error=True)
NAME = 'hexcom_unseen'


class Startup(ctypes.Structure):
    _fields_ = [('cb', w.DWORD), ('reserved', w.LPWSTR), ('desktop', w.LPWSTR), ('title', w.LPWSTR)] + [(n, w.DWORD) for n in ('x', 'y', 'cx', 'cy', 'cc', 'cr', 'fill', 'flags')] + \
        [('show', w.WORD), ('more', w.WORD), ('extra', ctypes.c_void_p), ('stdin', w.HANDLE), ('stdout', w.HANDLE), ('stderr', w.HANDLE)]


class Started(ctypes.Structure):
    _fields_ = [('process', w.HANDLE), ('thread', w.HANDLE), ('pid', w.DWORD), ('tid', w.DWORD)]


class Limits(ctypes.Structure):        # JOBOBJECT_EXTENDED_LIMIT_INFORMATION, only the flags are used
    _fields_ = [('times', ctypes.c_int64 * 2), ('flags', w.DWORD), ('rest', ctypes.c_byte * 124)]


def main():
    seconds, command = float(sys.argv[1]), subprocess.list2cmdline(sys.argv[2:])
    for f, r in ((user.CreateDesktopW, w.HANDLE), (kern.GetStdHandle, w.HANDLE), (kern.CreateJobObjectW, w.HANDLE)): f.restype = r
    user.CreateDesktopW.argtypes = [w.LPCWSTR, w.LPCWSTR, ctypes.c_void_p, w.DWORD, w.DWORD, ctypes.c_void_p]
    desk = user.CreateDesktopW(NAME, None, None, 0, 0x10000000, None)
    if not desk: raise ctypes.WinError(ctypes.get_last_error())
    s, p = Startup(), Started(); s.cb = ctypes.sizeof(s); s.desktop = NAME; s.flags = 0x100
    kern.SetHandleInformation.argtypes = [w.HANDLE, w.DWORD, w.DWORD]
    for name, n in (('stdin', -10), ('stdout', -11), ('stderr', -12)):
        h = kern.GetStdHandle(w.DWORD(n & 0xffffffff)); setattr(s, name, h)
        if h: kern.SetHandleInformation(h, 1, 1)
    # whatever happens to this script, the program and its children end with it
    job = kern.CreateJobObjectW(None, None); lim = Limits(); lim.flags = 0x2000
    kern.SetInformationJobObject.argtypes = [w.HANDLE, ctypes.c_int, ctypes.c_void_p, w.DWORD]
    if not kern.SetInformationJobObject(w.HANDLE(job), 9, ctypes.byref(lim), ctypes.sizeof(lim)): raise ctypes.WinError(ctypes.get_last_error())
    if not kern.CreateProcessW(None, ctypes.create_unicode_buffer(command), None, None, True, 0x4 | 0x08000000, None, None, ctypes.byref(s), ctypes.byref(p)):
        raise ctypes.WinError(ctypes.get_last_error())
    kern.AssignProcessToJobObject(w.HANDLE(job), w.HANDLE(p.process)); kern.ResumeThread(w.HANDLE(p.thread))
    if kern.WaitForSingleObject(w.HANDLE(p.process), int(seconds * 1000)) == 0x102:
        kern.TerminateJobObject(w.HANDLE(job), 124); return 124
    code = w.DWORD(); kern.GetExitCodeProcess(w.HANDLE(p.process), ctypes.byref(code)); return code.value


sys.exit(main())
