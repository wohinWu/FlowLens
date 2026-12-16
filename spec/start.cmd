@echo off
setlocal
cd /d "%~dp0"
set "LOCAL_NODE=%LOCALAPPDATA%\Author Software\nvm\installs\v24.21.0"
if exist "%LOCAL_NODE%\node.exe" set "PATH=%LOCAL_NODE%;%PATH%"
set "ASTRO_TELEMETRY_DISABLED=1"
if exist "..\Build\corepack" set "COREPACK_HOME=%~dp0..\Build\corepack"
if not exist "node_modules\astro" (
    call pnpm.cmd install --frozen-lockfile
    if errorlevel 1 goto fail
)
call pnpm.cmd dev
if not errorlevel 1 exit /b 0
:fail
echo Check Node.js 22.12+ and pnpm 10.32.1, then see spec\README.md.
pause
exit /b 1
