@echo off
rem Double-click me: the economy view. Reads data\ as it is now (through the sim's own rate functions), writes one offline page and opens it.
rem Change a number in data\, double-click again: the purple "was" marks and the Problems tab show what moved.
setlocal
cd /d "%~dp0"
title Economy view
echo Reading the data...
set "PAGE=%~dp0.economy\economy.html"
dotnet run -c Release --project tools\economy -- --quiet --out "%PAGE%"
if errorlevel 1 (
  echo.
  echo That did not work, the reason is in the lines above. Nothing was opened.
  pause
  exit /b 1
)
if not defined ECONOMY_NO_OPEN start "" "%PAGE%"
