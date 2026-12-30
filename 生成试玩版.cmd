@echo off
cd /d "%~dp0"
call dev.cmd publish
if errorlevel 1 (
  pause
  exit /b 1
)
pause
