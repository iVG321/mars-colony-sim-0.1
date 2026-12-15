@echo off
rem Mars Colony Sim 0.1: build the view and play the 4-crew start. Extra switches pass through, e.g.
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
if not exist "game\.godot\imported" (
  echo First run: importing textures...
  "%GODOT:.exe=_console.exe%" --headless --path game --import
)
start "" "%GODOT%" --path game --maximized -- %*
