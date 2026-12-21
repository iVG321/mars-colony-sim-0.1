# The check before a merge (ARCHITECTURE.md section 7): builds the runner, then runs side by side
#   - the hint-following bot to sol 300 on the normal and the tight start: nobody may die
#   - the build check and the save check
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
    $dll = 'src/Runner/bin/Release/net8.0/MarsColony.Runner.dll'
    $checks = [ordered]@{
        'hints-normal' = "--sols $Sols --every 30 --horizon 5 --follow-hints"
        'hints-tight'  = "--scenario data/scenarios/start_tight.json --sols $Sols --every 30 --horizon 5 --follow-hints"
        'build-check'  = '--check-build'
        'save-check'   = '--check-saves 20 --sols 60'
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
        if (-not $ok) { $bad++ }
        $took = [int]($r.P.ExitTime - $r.P.StartTime).TotalSeconds
        Write-Host ("{0}  {1} ({2} s)" -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $r.Name, $took)
        if (-not $ok) { Get-Content "$logs/$($r.Name).txt", "$logs/$($r.Name).err.txt" | Select-String '^\s+deaths:|FAILED|xception' | ForEach-Object { $_.Line } | Select-Object -Unique | ForEach-Object { Write-Host "      $_" } }
    }
    exit [int]($bad -gt 0)
}
finally { Pop-Location }
