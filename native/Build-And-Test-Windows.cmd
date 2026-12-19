@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\verify-windows.ps1" -IncludeBenchmarks %*
set "watchers_exit=%ERRORLEVEL%"
echo.
if not "%watchers_exit%"=="0" echo Verification stopped. See the error and retained files above.
pause
exit /b %watchers_exit%
