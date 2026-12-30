@echo off
cd /d "%~dp0"
call dev.cmd run
if errorlevel 1 (
  pause
  exit /b 1
)
