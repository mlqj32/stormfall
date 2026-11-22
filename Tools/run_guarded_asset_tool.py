"""Run an isolated asset preparation process; stop its tree at 80% physical RAM."""
import ctypes, subprocess, sys, time
from pathlib import Path

class Memory(ctypes.Structure):
    _fields_ = [('length',ctypes.c_ulong),('load',ctypes.c_ulong)] + [(n,ctypes.c_ulonglong) for n in ('total','available','page','freepage','virtual','freevirtual','extended')]

def usage():
    m=Memory();m.length=ctypes.sizeof(m)
    if not ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m)):raise RuntimeError('Memory query failed')
    return 100*(1-m.available/m.total)

log=Path(sys.argv[1]);log.parent.mkdir(parents=True,exist_ok=True)
peak=usage()
if peak>=80:raise RuntimeError(f'STOP: physical RAM {peak:.1f}% >= 80%')
with log.open('w',encoding='utf8') as stream:
    proc=subprocess.Popen(sys.argv[2:],stdout=stream,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW)
    started=time.monotonic()
    try:
        while proc.poll() is None:
            peak=max(peak,usage())
            if peak>=80:raise RuntimeError(f'STOP: physical RAM {peak:.1f}% >= 80%')
            if time.monotonic()-started>900:raise RuntimeError('STOP: asset operation exceeded 15 minutes')
            time.sleep(.5)
    finally:
        if proc.poll() is None:subprocess.run(['taskkill','/PID',str(proc.pid),'/T','/F'],capture_output=True)
print(f'exit={proc.returncode}; peak physical RAM={peak:.2f}%; log={log}')
sys.exit(proc.returncode)
