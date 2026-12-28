# The check before a merge (ARCHITECTURE.md section 7): builds the runner and the game (either failing fails), then runs side by side
#   - the quick bot on the normal start, taking HALE-9's advice (--play): nobody may die, and its saves must load back equal
#   - the same on the tight start, which only pushes the systems (Ivo, 2026-12-21): deaths are reported, a crash or a broken ledger fails
#   - the quick bot gone wild (--wild SEED): any key, any building, anywhere, for 40 sols: people may die, the game may not break
#   - the build check and the save check
#   - the solver's rules on random problems, only when the solver or that check changed
# What the quick bot saw that no player should see is counted at the end of its log (DoorChecks.cs) and fails nothing.
# How far it goes follows from what changed since the branch left origin/main, uncommitted and new files too (Ivo, 2026-12-25):
# 100 sols when all of it is graphics, UI and the like (the list below), else 300. When git cannot say: 300, and the solver check runs.
# Usage: powershell -File tools/gate.ps1 [-Sols 300]      Logs: .gate/   Exit code 1 if anything failed.
param([int]$Sols)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root '.gate'
New-Item -ItemType Directory -Force $logs | Out-Null

# What cannot move a run. A file not on this list means 300 sols: add a new view-only data file here. All of src/ is off it, the hints
# too: the bot presses their keys. So is data/hale.json: beside the words it has the numbers that pick the next goal.
$everyday = '^(game|docs|art|reference|tools)/', '\.(md|bat)$',
    '^data/(album|bags|camera|clock|console|display|evening|inside|lessons|lights|machines|marks|motions|room_opening|sounds)\.json$'
$solver = '^src/Solver/', '(^|/)SolverCheck[^/]*$'

# The files changed since the branch left origin/main, committed or not. Throws when git cannot say.
function Get-Changed {
    $ErrorActionPreference = 'Continue'   # a mere warning of git's must not stop it: its exit code counts
    function Ask { $out = git -c core.quotepath=off @args 2>$null; if ($LASTEXITCODE -ne 0) { throw "git $($args[0]) failed" }; $out }
    if (Ask rev-parse --show-prefix) { throw 'this folder is not a repo of its own' }
    $base = Ask merge-base origin/main HEAD
    Ask diff --name-only --no-renames $base   # a moved file counts where it was and where it went
    Ask ls-files --others --exclude-standard
}

Push-Location $root
try {
    $unknown = $null
    try { $changed = @(Get-Changed | ForEach-Object { $_.Trim('"') }) } catch { $unknown = "cannot tell what changed ($($_.Exception.Message))" }
    $far = @($changed | Where-Object { $f = $_; -not ($everyday | Where-Object { $f -match $_ }) })
    $checkSolver = $unknown -or ($changed | Where-Object { $f = $_; $solver | Where-Object { $f -match $_ } })
    if ($PSBoundParameters.ContainsKey('Sols')) { $why = 'given by hand' }
    elseif ($unknown) { $Sols = 300; $why = $unknown }
    elseif ($far) {
        $Sols = 300
        $lost = @($far | Where-Object { $_ -notmatch '^(src|data)/' })
        $why = if ($lost) { "cannot place $($lost[0])" } else { "$($far[0]) changed, and code or data there can move a run" }
        if ($far.Count -gt 1) { $why += " (and $($far.Count - 1) more)" }
    }
    else { $Sols = 100; $why = "nothing that can move a run changed (files changed: $($changed.Count))" }
    Write-Host "quick bot: $Sols sols, $why"
    if (-not $checkSolver) { Write-Host 'skip  solver-check: neither the solver nor its check changed' }

    dotnet build src/Runner -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { Write-Host 'FAIL  build'; exit 1 }
    dotnet build game/MarsColony.View.csproj --nologo -v q
    if ($LASTEXITCODE -ne 0) { Write-Host 'FAIL  build (game)'; exit 1 }
    $dll = 'src/Runner/bin/Release/net8.0/MarsColony.Runner.dll'
    $checks = [ordered]@{
        'quick-normal' = "--play --sols $Sols --every 100 --horizon 5"
        'quick-tight'  = "--scenario data/scenarios/start_tight.json --play --sols $Sols --every 100 --horizon 5"
        'quick-wild-1' = '--wild 1 --sols 40 --every 100 --horizon 1'
        'quick-wild-2' = '--wild 2 --sols 40 --every 100 --horizon 1'
        'build-check'  = '--check-build'
        'save-check'   = '--check-saves 20 --sols 60'
    }
    if ($checkSolver) { $checks['solver-check'] = '--check-solver 100000' }
    $runs = foreach ($name in $checks.Keys) {
        $p = Start-Process dotnet -ArgumentList "$dll $($checks[$name])" -NoNewWindow -PassThru -RedirectStandardOutput "$logs/$name.txt" -RedirectStandardError "$logs/$name.err.txt"
        $null = $p.Handle   # keeps the exit code readable after it ends
        [pscustomobject]@{ Name = $name; P = $p; Start = Get-Date }
    }
    $bad = 0
    foreach ($r in $runs) {
        $r.P.WaitForExit()
        $ok = $r.P.ExitCode -eq 0
        # the stress run ended by itself with deaths and nothing worse: a note, not a failure
        $note = -not $ok -and $r.Name -eq 'quick-tight' -and (Select-String -Quiet '^FAILED: \d+ deaths' "$logs/$($r.Name).txt") -and -not (Get-Item "$logs/$($r.Name).err.txt").Length
        if ($note) { $ok = $true }
        if (-not $ok) { $bad++ }
        $took = [int]($r.P.ExitTime - $r.Start).TotalSeconds
        Write-Host ("{0}  {1} ({2} s)" -f $(if ($note) { 'note' } elseif ($ok) { 'ok  ' } else { 'FAIL' }), $r.Name, $took)
        if ($note -or -not $ok) { Get-Content "$logs/$($r.Name).txt", "$logs/$($r.Name).err.txt" | Select-String '^\s+deaths:|FAILED|xception' | ForEach-Object { $_.Line } | Select-Object -Unique | ForEach-Object { Write-Host "      $_" } }
    }
    exit [int]($bad -gt 0)
}
finally { Pop-Location }
