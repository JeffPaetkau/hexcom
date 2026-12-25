@echo off
rem Builds the game, imports new pictures and models if the version changed, then plays the raid. Double-click it, or run it from a terminal.
setlocal
cd /d "%~dp0"
set "GODOT=%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64"
dotnet build Hexcom.sln --nologo -v q || (echo The build failed. & pause & exit /b 1)
set "HEAD="
set "DONE="
for /f %%h in ('git rev-parse HEAD') do set "HEAD=%%h"
if exist "game\.godot\imported_at.txt" set /p DONE=<"game\.godot\imported_at.txt"
if not "%HEAD%"=="%DONE%" (
  echo Getting new pictures and models ready. This takes a minute or two after an update.
  "%GODOT%_console.exe" --headless --path game --import >nul 2>&1
  >"game\.godot\imported_at.txt" echo %HEAD%
)
start "" "%GODOT%.exe" --path "%~dp0game" %*
