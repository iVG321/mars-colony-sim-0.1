# The check before a merge (ARCHITECTURE.md section 7): builds the runner and the game (either failing fails), then runs side by side
#   - the hint-following bot to sol 300 on the normal start: nobody may die
#   - the same on the tight start, which only pushes the systems (Ivo, 2026-12-21): deaths are reported, a crash or a broken ledger fails
#   - the build check, the save check, and the solver's rules on random problems
# Usage: powershell -File tools/gate.ps1 [-Sols 300]      Logs: .gate/   Exit code 1 if anything failed.
param([int]$Sols = 300)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root '.gate'
New-Item -ItemType Directory -Force $logs | Out-Null
Push-Location $root
try {
    dotnet build src/Runner -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { Write-Host 'FAIL  build'; exit 1 }
    dotnet build game/MarsColony.View.csproj --nologo -v q
    if ($LASTEXITCODE -ne 0) { Write-Host 'FAIL  build (game)'; exit 1 }
    $dll = 'src/Runner/bin/Release/net8.0/MarsColony.Runner.dll'
    $checks = [ordered]@{
        'hints-normal' = "--sols $Sols --every 30 --horizon 5 --follow-hints"
        'hints-tight'  = "--scenario data/scenarios/start_tight.json --sols $Sols --every 30 --horizon 5 --follow-hints"
        'build-check'  = '--check-build'
        'save-check'   = '--check-saves 20 --sols 60'
        'solver-check' = '--check-solver 100000'
    }
    $runs = foreach ($name in $checks.Keys) {
        $p = Start-Process dotnet -ArgumentList "$dll $($checks[$name])" -NoNewWindow -PassThru -RedirectStandardOutput "$logs/$name.txt" -RedirectStandardError "$logs/$name.err.txt"
        $null = $p.Handle   # keeps the exit code readable after it ends
        [pscustomobject]@{ Name = $name; P = $p }
    }
    $bad = 0
    foreach ($r in $runs) {
        $r.P.WaitForExit()
        $ok = $r.P.ExitCode -eq 0
        # the stress run ended by itself with deaths and nothing worse: a note, not a failure
        $note = -not $ok -and $r.Name -eq 'hints-tight' -and (Select-String -Quiet '^FAILED: \d+ deaths' "$logs/$($r.Name).txt") -and -not (Get-Item "$logs/$($r.Name).err.txt").Length
        if ($note) { $ok = $true }
        if (-not $ok) { $bad++ }
        $took = [int]($r.P.ExitTime - $r.P.StartTime).TotalSeconds
        Write-Host ("{0}  {1} ({2} s)" -f $(if ($note) { 'note' } elseif ($ok) { 'ok  ' } else { 'FAIL' }), $r.Name, $took)
        if ($note -or -not $ok) { Get-Content "$logs/$($r.Name).txt", "$logs/$($r.Name).err.txt" | Select-String '^\s+deaths:|FAILED|xception' | ForEach-Object { $_.Line } | Select-Object -Unique | ForEach-Object { Write-Host "      $_" } }
    }
    exit [int]($bad -gt 0)
}
finally { Pop-Location }
