@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Start-WebsiteWithGmail.ps1" %*
set "START_EXIT_CODE=%ERRORLEVEL%"
pause
exit /b %START_EXIT_CODE%
