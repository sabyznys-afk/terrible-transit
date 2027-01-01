param([string]$UnityExe = $env:UNITY_EXE)
# Builds the Windows player (run_unity.ps1 -Mode build) and packages it for the owner:
#   Game/Build/OwnerPlaytest/<short-sha>/                     the player and VERSION.txt
#   Game/Build/OwnerPlaytest/TerribleTransit-<short-sha>.zip  the same files
# Game/Build is not tracked by git. Needs git on PATH. Never commit the output.
# Exit 0 only when Unity reported a successful build in this run and both the folder and the zip were written.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
if (-not $UnityExe -or -not (Test-Path $UnityExe)) { Write-Host 'Give -UnityExe or set UNITY_EXE to Unity.exe'; exit 3 }

function Get-Revision {
  $sha = & git -C $root rev-parse HEAD
  if ($LASTEXITCODE -ne 0 -or -not $sha) { throw 'git rev-parse HEAD failed' }
  $changes = @(& git -C $root status --porcelain)
  if ($LASTEXITCODE -ne 0) { throw 'git status failed' }
  [pscustomobject]@{ Sha = "$sha".Trim(); Dirty = $changes.Count -gt 0; Branch = "$(& git -C $root rev-parse --abbrev-ref HEAD)".Trim() }
}

$before = Get-Revision
$short = $before.Sha.Substring(0, 8)
# a child process: run_unity.ps1 ends with 'exit', and its exit code is the result
& powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\run_unity.ps1" -Mode build -UnityExe $UnityExe
if ($LASTEXITCODE -ne 0) { Write-Host "Build failed (run_unity.ps1 exit $LASTEXITCODE); nothing packaged"; exit $LASTEXITCODE }
# an exe of an earlier build may still lie in Game/Build: only this run's log (run_unity.ps1 removes the old one) proves a new build
if (-not (Select-String -Path "$root\Reports\unity_build.log" -Pattern 'Build result: Succeeded' -Quiet)) { Write-Host 'The Unity log does not report a successful build; nothing packaged'; exit 6 }
$after = Get-Revision
if ($after.Sha -ne $before.Sha) { Write-Host "HEAD moved during the build ($($before.Sha) -> $($after.Sha)); nothing packaged"; exit 6 }

$build = Join-Path $root 'Game\Build'
$out = Join-Path $build 'OwnerPlaytest'
$dest = Join-Path $out $short
$zip = Join-Path $out "TerribleTransit-$short.zip"
if (Test-Path $dest) {
  # only a folder this script made earlier is replaced
  if (-not (Test-Path (Join-Path $dest 'VERSION.txt'))) { Write-Host "$dest exists without VERSION.txt; move it away first"; exit 6 }
  Remove-Item -Recurse -Force $dest
}
if (Test-Path $zip) { Remove-Item -Force $zip }
New-Item -ItemType Directory -Force $dest | Out-Null
# everything the build wrote, without the other players and Unity's do-not-ship folders
Get-ChildItem -Force $build | Where-Object { $_.Name -notin 'OwnerPlaytest', 'Demo', 'Dev' -and $_.Name -notmatch 'DoNotShip|DontShipIt' } |
  ForEach-Object { Copy-Item -Recurse -Force -LiteralPath $_.FullName -Destination $dest }
if (-not (Test-Path (Join-Path $dest 'TerribleTransit.exe'))) { Write-Host "No TerribleTransit.exe in $dest"; exit 6 }

$editor = Select-String -Path "$root\Game\ProjectSettings\ProjectVersion.txt" -Pattern '^m_EditorVersion:\s*(\S+)' | ForEach-Object { $_.Matches[0].Groups[1].Value }
@(
  "commit: $($before.Sha)"
  "branch: $($before.Branch)"
  "dirty: $(($before.Dirty -or $after.Dirty).ToString().ToLowerInvariant())"
  "built: $((Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ'))"
  "unity: $editor"
) | Set-Content -Encoding ascii (Join-Path $dest 'VERSION.txt')
if ($before.Dirty -or $after.Dirty) { Write-Host 'WARNING: the working tree has uncommitted changes; the commit alone does not describe this build' }

Compress-Archive -Path (Join-Path $dest '*') -DestinationPath $zip
if (-not (Test-Path $zip)) { Write-Host "No zip at $zip"; exit 6 }
Write-Host "Owner playtest package: $dest"
Write-Host "Zip: $zip"
exit 0
