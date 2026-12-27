@echo off
rem Builds the game, imports new pictures and models if the version changed, then plays the raid. Double-click it, or run it from a terminal.
rem Anything after it goes to Godot: play.cmd -- --seed 11
setlocal
cd /d "%~dp0"
set "GODOT=%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64"
dotnet build Hexcom.sln --nologo -v q || (echo The build failed. & pause & exit /b 1)
set "HEAD="
set "DONE="
set "TRIES=0"
for /f %%h in ('git rev-parse HEAD') do set "HEAD=%%h"
if exist "game\.godot\imported_at.txt" set /p DONE=<"game\.godot\imported_at.txt"
if "%HEAD%"=="%DONE%" goto play
echo Getting new pictures and models ready. This takes a minute or two after an update.
:import
rem Godot now and then crashes as it closes, after the work is done. A second go is quick and settles it.
set /a TRIES+=1
"%GODOT%_console.exe" --headless --path game --import >"game\.godot\import.log" 2>&1
if not errorlevel 1 if not errorlevel 0 goto again
if errorlevel 1 goto again
>"game\.godot\imported_at.txt" echo %HEAD%
goto play
:again
if %TRIES% lss 3 goto import
echo Some of it did not import; starting anyway. The log is game\.godot\import.log
:play
start "" "%GODOT%.exe" --path "%~dp0game" %*
