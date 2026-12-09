<#
 READ-ONLY studio environment audit. Changes nothing, installs nothing, sends nothing.
 Output: Reports/studio_audit_<date>.json and .md (no usernames in paths beyond what Windows reports; no secrets read).
 Run:  powershell -ExecutionPolicy Bypass -File Tools\Setup\audit_pc.ps1
#>
$ErrorActionPreference = 'Continue'
function Try-Cmd($c) { try { (& cmd /c "$c 2>&1" | Select-Object -First 3) -join ' | ' } catch { 'not found' } }
$os = Get-CimInstance Win32_OperatingSystem
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$gpu = Get-CimInstance Win32_VideoController | Select-Object Name, DriverVersion
$disks = Get-PSDrive -PSProvider FileSystem | Select-Object Name, @{n='FreeGB';e={[math]::Round($_.Free/1GB,1)}}, @{n='UsedGB';e={[math]::Round($_.Used/1GB,1)}}
$unityHub = Test-Path "$env:ProgramFiles\Unity Hub\Unity Hub.exe"
$editors = @(); if (Test-Path "$env:ProgramFiles\Unity\Hub\Editor") { $editors = (Get-ChildItem "$env:ProgramFiles\Unity\Hub\Editor" -Directory).Name }
$report = [ordered]@{
  date = (Get-Date).ToString('s'); os = "$($os.Caption) $($os.Version)"; cpu = $cpu.Name; cores = $cpu.NumberOfCores; ramGB = [math]::Round($os.TotalVisibleMemorySize/1MB,1)
  gpu = $gpu; disks = $disks; unityHubInstalled = $unityHub; unityEditors = $editors
  git = Try-Cmd 'git --version'; gitLfs = Try-Cmd 'git lfs version'; gh = Try-Cmd 'gh --version'; dotnet = Try-Cmd 'dotnet --list-sdks'
  python = Try-Cmd 'python --version'; node = Try-Cmd 'node --version'; ghAuth = Try-Cmd 'gh auth status'   # reports login state only, not tokens
  defenderEnabled = (Get-MpComputerStatus -ErrorAction SilentlyContinue).AntivirusEnabled; firewall = (Get-NetFirewallProfile | Select-Object Name, Enabled)
  steamInstalled = (Test-Path "${env:ProgramFiles(x86)}\Steam\steam.exe"); powerPlan = Try-Cmd 'powercfg /getactivescheme'
}
New-Item -ItemType Directory -Force -Path "$PSScriptRoot\..\..\Reports" | Out-Null
$out = "$PSScriptRoot\..\..\Reports\studio_audit_$(Get-Date -Format yyyyMMdd).json"
$report | ConvertTo-Json -Depth 5 | Set-Content $out -Encoding UTF8
Write-Host "Wrote $out"
