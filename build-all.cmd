@echo off
setlocal
cd /d "%~dp0"

echo === [1/2] build.ps1 : proxy + host + manager + tests ===
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 goto fail

echo.
echo === [2/2] build-portable-zip.py : package ===
python "%~dp0build-portable-zip.py"
if errorlevel 1 goto fail

echo.
echo === DONE ===
pause
exit /b 0

:fail
echo.
echo === FAILED (exit %errorlevel%) ===
pause
exit /b 1
