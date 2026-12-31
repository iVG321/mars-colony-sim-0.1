@echo off
rem Mars Colony Sim 0.1, SKELETON 18b (throwaway): its own saves and settings (%APPDATA%\Godot\app_userdata\Mars Colony Sim SKELETON 18b), never the real 0.1 game's. Extra switches pass through, e.g.
rem   play.bat --tight          the tight-power start (3 panels, a small Kilopower, three stand-in loads)
rem   play.bat --skip-to 0.6    start at sol 0.6 (evening)
rem   play.bat --crew 1000      1000 colonists on copied sites (dummy buildings), for the tick budget
setlocal
cd /d "%~dp0"
set "GODOT="
for /d %%D in ("%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*") do (
  if exist "%%~D\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" set "GODOT=%%~D\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
)
if "%GODOT%"=="" (
  echo Godot 4.7.2 Mono was not found under %LOCALAPPDATA%\Microsoft\WinGet\Packages.
  pause
  exit /b 1
)
echo Building...
dotnet build game\MarsColony.View.csproj -nologo -v q
if errorlevel 1 (
  pause
  exit /b 1
)
rem Godot needs new pictures imported before the game can show them (else they are black boxes): on the first run, and whenever a picture,
rem font or shader in game\ is newer than the last import (after a git pull)
powershell -NoProfile -Command "$m='game\.godot\imported.stamp'; if (-not (Test-Path 'game\.godot\imported') -or -not (Test-Path $m)) { exit 1 }; $t=(Get-Item $m).LastWriteTimeUtc; if (Get-ChildItem game\art -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -ne '.import' -and $_.LastWriteTimeUtc -gt $t } | Select-Object -First 1) { exit 1 }; exit 0"
if errorlevel 1 (
  echo Importing new pictures, a few seconds...
  "%GODOT:.exe=_console.exe%" --headless --path game --import >nul 2>&1
  echo imported> "game\.godot\imported.stamp"
)
start "" "%GODOT%" --path game --maximized -- %*
