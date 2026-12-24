# J12: install / first-run / uninstall check of the Windows player on a CLEAN machine (Windows Sandbox or VM). WRITTEN, NOT RUN.
# Scope, honestly: this simulates "install" by copying the build folder (no Steam client, no installer, no depot download) and
# "uninstall" by deleting it. A real Steam install/uninstall and the human O08 check are NOT covered and stay open.
# Run INSIDE the sandbox/VM (clean_machine.wsb does it). Needs no dev tools: only PowerShell 5.1 and the build.
#   -BuildDir   folder holding TerribleTransit.exe (read-only mapped folder is fine)
#   -OutDir     where the report goes (mapped, writable)
#   -RunSeconds how long the first run must stay alive without crashing (default 60)
# Launch switch: -batchmode is NOT used (it would skip the window and the menu). The game is started muted per project rule; there is
# no mute command-line switch in the game, so -screen-fullscreen 0 plus the Windows sandbox having no audio device is relied on.
# Exit: 0 = every step passed, 1 = a step failed, 3 = bad arguments. The report is Reports\j12_clean_machine.json in OutDir.
param([string]$BuildDir = 'C:\Users\WDAGUtilityAccount\Desktop\Build', [string]$OutDir = 'C:\Users\WDAGUtilityAccount\Desktop\Out', [int]$RunSeconds = 60,
      [string]$Exe = 'TerribleTransit.exe')
$ErrorActionPreference = 'Stop'
$steps = New-Object System.Collections.ArrayList
function Step($name, [scriptblock]$body) {
  $r = [ordered]@{ step = $name; ok = $false; detail = '' }
  try { $d = & $body; $r.ok = $true; $r.detail = [string]$d } catch { $r.detail = $_.Exception.Message }
  [void]$steps.Add($r); Write-Host ("{0,-28} {1}  {2}" -f $name, $(if ($r.ok) { 'PASS' } else { 'FAIL' }), $r.detail)
  return $r.ok
}
if (-not (Test-Path (Join-Path $BuildDir $Exe))) { Write-Error "Build not found: $BuildDir\$Exe"; exit 3 }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$inst = 'C:\TTInstall'; $log = Join-Path $OutDir 'player_first_run.log'
$devTools = @('Unity.exe', 'git.exe', 'python.exe', 'dotnet.exe', 'code.exe')
Step 'clean machine (no dev tools)' { $found = $devTools | Where-Object { Get-Command $_ -ErrorAction SilentlyContinue }; if ($found) { throw "dev tools present: $($found -join ', ')" }; 'none of ' + ($devTools -join ', ') } | Out-Null
$ok = Step 'install (copy build)' { Remove-Item -Recurse -Force $inst -ErrorAction SilentlyContinue; Copy-Item -Recurse -Force $BuildDir $inst; $n = (Get-ChildItem -Recurse -File $inst).Count; if ($n -lt 5) { throw "only $n files copied" }; "$n files" }
$proc = $null
if ($ok) {
  $ok = Step 'first run starts' {
    $script:proc = Start-Process -FilePath (Join-Path $inst $Exe) -ArgumentList @('-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '800', '-logFile', "`"$log`"") -PassThru
    Start-Sleep -Seconds 10; if ($script:proc.HasExited) { throw "exited after <10 s with code $($script:proc.ExitCode)" }; 'alive after 10 s, pid ' + $script:proc.Id }
}
if ($ok) {
  Step 'stays alive' { $left = [Math]::Max(0, $RunSeconds - 10); Start-Sleep -Seconds $left; if ($proc.HasExited) { throw "crashed or quit at <$RunSeconds s, code $($proc.ExitCode)" }; "alive $RunSeconds s, working set $([int]($proc.WorkingSet64/1MB)) MB" } | Out-Null
  Step 'player log has no errors' {
    if (-not (Test-Path $log)) { throw 'no player log written' }
    $bad = Select-String -Path $log -Pattern 'Exception|error CS|Fatal|DllNotFoundException|Failed to load' | Select-Object -First 5
    if ($bad) { throw ('log lines: ' + (($bad | ForEach-Object { $_.Line.Trim() }) -join ' | ')) }; 'no Exception/Fatal/DllNotFound lines' } | Out-Null
  Step 'quit' { if (-not $proc.HasExited) { $null = $proc.CloseMainWindow(); if (-not $proc.WaitForExit(15000)) { $proc.Kill(); throw 'did not close in 15 s, killed' } }; 'closed' } | Out-Null
}
Step 'uninstall (delete build)' { Start-Sleep -Seconds 2; Remove-Item -Recurse -Force $inst; if (Test-Path $inst) { throw 'folder still there' }; 'folder removed' } | Out-Null
$fail = @($steps | Where-Object { -not $_.ok }).Count
$rep = [ordered]@{ task = 'J12'; generated_utc = (Get-Date).ToUniversalTime().ToString('s') + 'Z'; scope = 'copy-install, first run, quit, delete; NOT a Steam install, NOT the O08 human check';
                   steps = $steps; failed = $fail; result = $(if ($fail) { 'FAIL' } else { 'PASS' }) }
$rep | ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 (Join-Path $OutDir 'j12_clean_machine.json')
Write-Host "J12 clean-machine result: $($rep.result) ($fail failed step(s))"
exit $(if ($fail) { 1 } else { 0 })
