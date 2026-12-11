# One side of the network check between two computers. Copy Game\Build (the whole folder) and this script to the second PC.
#
#   First PC (host):    powershell -ExecutionPolicy Bypass -File two_pc.ps1 -Role host
#   Second PC (join):   powershell -ExecutionPolicy Bypass -File two_pc.ps1 -Role join -Address <address the host printed>
#
# Both PCs must be on the same network. Windows may ask to let the game through the firewall: allow it on private networks.
# The script changes no setting. Each side writes a report (.json) and the game log next to this script.
param(
    [Parameter(Mandatory = $true)][ValidateSet('host', 'join')][string]$Role,
    [string]$Address,
    [string]$Exe,
    [int]$Port = 47700,
    [int]$Seconds = 60
)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Exe) {
    $Exe = @("$here\TerribleTransit.exe", "$here\Build\TerribleTransit.exe", "$here\..\..\Game\Build\TerribleTransit.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Exe -or -not (Test-Path $Exe)) { Write-Error "TerribleTransit.exe not found; pass -Exe <path>"; exit 2 }

if ($Role -eq 'host' -and -not $Address) {
    # the adapter with a router, so a virtual one is not picked
    $Address = Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | Select-Object -First 1 | ForEach-Object { $_.IPv4Address[0].IPAddress }
}
if (-not $Address) { Write-Error "pass -Address <the host's address>"; exit 2 }

$report = Join-Path $here "two_pc_$Role.json"
$log = Join-Path $here "two_pc_$Role.log"
Remove-Item $report -ErrorAction SilentlyContinue
$game = @('-ttNet', $Role, '-ttAddress', $Address, '-ttPort', "$Port", '-ttReport', "`"$report`"", '-logFile', "`"$log`"")
if ($Role -eq 'host') {
    Write-Host "Hosting on $Address port $Port. Start the second PC now."
    $game += @('-ttPlayers', '2', '-ttTake', 'Conductor', '-ttSeconds', "$($Seconds + 15)")
} else {
    $game += @('-ttName', $env:COMPUTERNAME, '-ttTake', 'Driver', '-ttSeconds', "$Seconds")
}
Start-Process -FilePath $Exe -ArgumentList $game -Wait

if (-not (Test-Path $report)) { Write-Host "FAIL: no report; see $log"; exit 1 }
$r = Get-Content $report -Raw | ConvertFrom-Json
$r | Format-List
$bad = @()
if ($Role -eq 'join') {
    if ($r.inShift -lt $Seconds - 1) { $bad += "in the shift only $($r.inShift) s" }
    if ($r.station -ne 'Driver') { $bad += "never got the wheel (has $($r.station))" }
    if ($r.states -lt $Seconds * 8) { $bad += "only $($r.states) state messages" }
    if ($r.busDistance -lt 20) { $bad += "the bus did not move" }
} elseif ($r.commands -lt 1) { $bad += "no request arrived from the other PC" }
if ($bad.Count) { $bad | ForEach-Object { Write-Host "FAIL: $_" }; exit 1 }
Write-Host "PASS ($Role side)"
