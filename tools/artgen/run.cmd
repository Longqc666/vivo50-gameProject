@echo off
rem D225 artgen launcher - picks a Python whose Pillow actually works.
rem Usage:  run.cmd --list
rem         run.cmd --dry-run
rem         run.cmd
rem         run.cmd --only bg_stairs,icon_key
setlocal
set "HERE=%~dp0"
set "VENV=%HERE%..\..\..\.venv\Scripts\python.exe"

if exist "%VENV%" (
  "%VENV%" "%HERE%artgen.py" %*
  exit /b %errorlevel%
)

where py >nul 2>nul
if not errorlevel 1 (
  py -3 -c "from PIL import Image, ImageDraw; ImageDraw.Draw(Image.new('RGB',(8,8))).ellipse((0,0,7,7))" >nul 2>nul
  if not errorlevel 1 (
    py -3 "%HERE%artgen.py" %*
    exit /b %errorlevel%
  )
  echo [warn] py -3 Pillow is broken on this machine, trying alternatives...
)

if defined D225_PYTHON (
  "%D225_PYTHON%" "%HERE%artgen.py" %*
  exit /b %errorlevel%
)

if exist "%USERPROFILE%\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe" (
  set "FALLBACK=%USERPROFILE%\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe"
  "%FALLBACK%" "%HERE%artgen.py" %*
  exit /b %errorlevel%
)

echo [error] No usable Python + Pillow found.
echo   Fix A: py -3 -m pip install --upgrade pillow
echo   Fix B: create a venv at the repo root (.venv) and run again
echo   Fix C: set D225_PYTHON to a python.exe that has Pillow
exit /b 2
