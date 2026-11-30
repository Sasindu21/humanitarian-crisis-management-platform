@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Verify-Project.ps1" %*
set "VERIFY_EXIT_CODE=%ERRORLEVEL%"
pause
exit /b %VERIFY_EXIT_CODE%
