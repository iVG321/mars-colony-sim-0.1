@echo off
rem Double-click me: the colony timeline, sols 0 to 100. Reads data\ as it is now, writes one offline page and opens it. Nothing you change on the page touches data\.
setlocal
cd /d "%~dp0"
title Colony timeline
echo Reading the data...
set "PAGE=%~dp0.economy\timeline.html"
dotnet run -c Release --project tools\economy -- --timeline --out "%PAGE%"
if errorlevel 1 (
  echo.
  echo That did not work, the reason is in the lines above. Nothing was opened.
  pause
  exit /b 1
)
if not defined ECONOMY_NO_OPEN start "" "%PAGE%"
