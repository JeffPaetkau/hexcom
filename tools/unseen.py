"""Runs a program on a Windows desktop of its own that is never shown: no window, no taskbar button, no stolen focus, and the graphics card draws as usual.
usage: python -I tools/unseen.py <seconds> <program> [arguments]      its output goes where this one's goes; the exit code is its own, 124 when time ran out
Only one runs at a time, whoever starts it, so card times can be trusted; the others wait their turn: first come, first served,
but every second asked for puts a run two seconds back, so ask for no more than needed. HEXCOM_FIRST=1 goes to the front and gets the processor before
all other work: only for what Jeff waits for, and for measuring. None starts while Jeff has the game open.
The seconds count from the start of the program, not from the start of the waiting."""
import ctypes, os, subprocess, sys, time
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


def jeff_plays():
    ask = "Get-CimInstance Win32_Process -Filter \"Name like 'Godot%'\" | ForEach-Object { $_.CommandLine }"
    out = subprocess.run(['powershell', '-NoProfile', '-Command', ask], capture_output=True, text=True, creationflags=0x08000000).stdout.replace('/', '\\').lower()
    return any('e:\\hexcom\\game' in l and ' -- ' not in l and '--headless' not in l for l in out.splitlines())


def wait_for_the_card(seconds):
    kern.CreateMutexW.restype = w.HANDLE
    turn = kern.CreateMutexW(None, False, 'hexcom_card'); told = False
    line = os.path.join(os.environ['LOCALAPPDATA'], 'Temp', 'hexcom_card'); os.makedirs(line, exist_ok=True)
    place = time.time_ns() + int(2e9 * seconds) - (3600 * 10**9 if os.environ.get('HEXCOM_FIRST') else 0)
    mine = '%020d_%d' % (place, os.getpid())
    ticket = os.open(os.path.join(line, mine), os.O_CREAT | os.O_RDWR | os.O_TEMPORARY)      # gone when closed, also if this process is killed
    while True:
        if min(os.listdir(line), default=mine) < mine: time.sleep(0.5)
        elif kern.WaitForSingleObject(w.HANDLE(turn), 500) in (0, 0x80):        # 0x80: the last holder died with it in hand
            if not jeff_plays(): os.close(ticket); return
            kern.ReleaseMutex(w.HANDLE(turn)); time.sleep(20)
        if not told: print('[unseen] waiting for the card', file=sys.stderr, flush=True); told = True


def hurry(job):        # high priority for everything in it: Godot's console starts a second program, which does not inherit it
    ids = (ctypes.c_uint64 * 65)()        # two counts of 32 bits, then the ids
    if not kern.QueryInformationJobObject(w.HANDLE(job), 3, ctypes.byref(ids), ctypes.sizeof(ids), None): return
    for pid in ids[1:1 + (ids[0] >> 32)]:
        h = kern.OpenProcess(0x200, False, w.DWORD(pid))
        if h: kern.SetPriorityClass(w.HANDLE(h), 0x80); kern.CloseHandle(w.HANDLE(h))


def main():
    seconds, command = float(sys.argv[1]), subprocess.list2cmdline(sys.argv[2:])
    wait_for_the_card(seconds)
    for f, r in ((user.CreateDesktopW, w.HANDLE), (kern.GetStdHandle, w.HANDLE), (kern.CreateJobObjectW, w.HANDLE), (kern.OpenProcess, w.HANDLE)): f.restype = r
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
    end = time.monotonic() + seconds
    if os.environ.get('HEXCOM_FIRST'):
        for _ in range(8): hurry(job); kern.WaitForSingleObject(w.HANDLE(p.process), 500)
    if kern.WaitForSingleObject(w.HANDLE(p.process), max(0, int((end - time.monotonic()) * 1000))) == 0x102:
        kern.TerminateJobObject(w.HANDLE(job), 124); return 124
    code = w.DWORD(); kern.GetExitCodeProcess(w.HANDLE(p.process), ctypes.byref(code)); return code.value


sys.exit(main())
