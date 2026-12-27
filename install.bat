@echo off
cd /d "%~dp0"
where py >nul 2>nul
if errorlevel 1 (
    python installer\installer.py %*
) else (
    py -3 installer\installer.py %*
)
echo.
pause
