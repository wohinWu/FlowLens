@echo off
setlocal
cd /d "%~dp0"
if not defined GODOT4 set "GODOT4=D:\Godot\Godot_v4.5.1-stable_win64.exe"
if not exist "%GODOT4%" (
    set "GODOT4="
    for %%G in (godot.exe godot4.exe) do if not "%%~$PATH:G"=="" set "GODOT4=%%~$PATH:G"
)
if not exist "%GODOT4%" (
    echo Open project.godot in Godot 4.5.1 or set GODOT4 to the full path of the standard executable.
    pause
    exit /b 1
)
if not exist ".godot\imported" (
    start "" /wait "%GODOT4%" --headless --path . --import
    if errorlevel 1 exit /b 1
)
start "" "%GODOT4%" --path .
