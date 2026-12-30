@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0"
for %%D in ("..") do set "WX=%%~fD"
set "DOTNET_ROOT=%WX%\Tools\dotnet"
set "DOTNET_CLI_HOME=%WX%\Tools\Local"
set "NUGET_PACKAGES=%WX%\Tools\Cache"
set "PATH=%DOTNET_ROOT%;%PATH%"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "GD=%WX%\Tools\Godot\Godot_v4.8-stable_mono_win64_console.exe"
set "CHECKS=%WX%\Checks"
rem The desktop shortcut opens this stable release path directly.
set "OUT=%WX%\release-M6"
set "BASE=%WX%\Tools\Template\windows_release_x86_64.exe"
if not exist "%DOTNET_ROOT%\dotnet.exe" goto :tools
if not exist "%GD%" goto :tools
if not exist "%CHECKS%" mkdir "%CHECKS%"
if /i "%~1"=="test" goto :test
if /i "%~1"=="verify" goto :verify
if /i "%~1"=="publish" goto :publish
if /i "%~1"=="publish-m6" goto :publish
if /i "%~1"=="build" goto :build
if /i "%~1"=="capture" goto :capture
if /i "%~1"=="run" goto :build
if /i "%~1"=="check" goto :build
if "%~1"=="" goto :build
echo Usage: dev.cmd [run, build, test, publish, publish-m6, check, verify]
echo        dev.cmd capture ^<scenario^> ^<output-directory^>
exit /b 2

:build
dotnet build WenXian.csproj --nologo || goto :failed
if /i "%~1"=="build" exit /b 0
if /i "%~1"=="check" goto :check
"%GD%" --path .
if errorlevel 1 goto :failed
exit /b 0

:capture
if "%~2"=="" goto :capture_usage
if "%~3"=="" goto :capture_usage
for %%D in ("%~3\.") do set "CAPTURE_DIR=%%~fD"
if not exist "%CAPTURE_DIR%" mkdir "%CAPTURE_DIR%" || goto :failed
dotnet build WenXian.csproj --nologo || goto :failed
"%GD%" --path . --windowed --resolution 1440x900 --log-file "%CAPTURE_DIR%\game.log" -- "--capture=%CAPTURE_DIR%\." "--scenario=%~2"
if errorlevel 1 goto :failed
exit /b 0

:capture_usage
echo Usage: dev.cmd capture ^<scenario^> ^<output-directory^>
exit /b 2

:check
"%GD%" --headless --path . --quit-after 5 --log-file "%CHECKS%\startup.log"
if errorlevel 1 goto :failed
findstr /C:"WENXIAN READY" "%CHECKS%\startup.log" >nul || goto :failed
echo Project started successfully.
exit /b 0

:verify
pwsh.exe -NoProfile -File "%~dp0Tests\Verify-Current.ps1" || goto :failed
exit /b 0

:test
dotnet run -c Release --project Tests -- "--out=%CHECKS%\simulation" --runs=30 || goto :failed
exit /b 0

:publish
if not exist "%BASE%" goto :tools
if not exist "%OUT%" mkdir "%OUT%"
dotnet publish WenXian.csproj -c ExportRelease -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -p:GodotTargetPlatform=windows -o "%OUT%\data_WenXian_windows_x86_64" || goto :failed
copy /Y "%BASE%" "%OUT%\WenXian.exe" >nul || goto :failed
"%GD%" --headless --path . --script Tests/Package.gd --quit-after 2 --log-file "%CHECKS%\package.log" -- "%OUT%"
if errorlevel 1 goto :failed
findstr /C:"PCK ok" "%CHECKS%\package.log" >nul || goto :failed
for %%F in (LICENSE.TXT THIRD-PARTY-NOTICES.TXT) do (
    copy /Y "%NUGET_PACKAGES%\microsoft.netcore.app.runtime.win-x64\10.0.16\%%F" "%OUT%\DOTNET-%%F" >nul || goto :failed
)
echo Windows version: "%OUT%\WenXian.exe"
exit /b 0

:tools
echo Missing local tools. Check the Tools folder beside this project.
:failed
echo Operation failed. Review the first error above.
exit /b 1
