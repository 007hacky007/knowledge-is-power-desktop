import sys

if sys.platform == "win32" and not sys.flags.utf8_mode:  # the files hold Greek and Czech text; the default there is the ANSI code page
    raise SystemExit("run this with Python's UTF-8 mode: set PYTHONUTF8=1 first (PowerShell: $env:PYTHONUTF8 = 1)")
