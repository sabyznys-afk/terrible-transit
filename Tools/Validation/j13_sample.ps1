# J13: sample a running player process into the CSV that check_j13_soak_log.py reads.
# Columns: timestamp (UTC ISO), working_set_bytes, handles, gc_heap_bytes. gc_heap_bytes is left EMPTY: the player has no GC logger,
# and an external sampler cannot read the Mono heap. The checker reports the GC heap as 'not measured' in that case.
# Usage: powershell -File Tools\Validation\j13_sample.ps1 -ProcessName TerribleTransit -Hours 8.5 -IntervalSeconds 60 -Out Reports\j13_soak_log.csv
# Stops early (and says so) if the process exits: that is a crash or quit, and the log is then too short to pass.
param([string]$ProcessName = 'TerribleTransit', [double]$Hours = 8.5, [int]$IntervalSeconds = 60, [string]$Out = "$PSScriptRoot\..\..\Reports\j13_soak_log.csv")
$dir = Split-Path -Parent $Out; if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
'timestamp,working_set_bytes,handles,gc_heap_bytes' | Set-Content -Encoding ascii $Out
$end = (Get-Date).AddHours($Hours); $n = 0
while ((Get-Date) -lt $end) {
  $p = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
  if (-not $p) { Write-Host "Process '$ProcessName' is gone after $n samples (crash or quit)."; exit 3 }
  $line = '{0},{1},{2},' -f (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ'), $p.WorkingSet64, $p.HandleCount
  Add-Content -Encoding ascii $Out $line; $n++
  Start-Sleep -Seconds $IntervalSeconds
}
Write-Host "Wrote $n samples to $Out"; exit 0
