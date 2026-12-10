# Clone the wrong-nebula tools at the commits pinned in toolchain.lock.json and build them.
# Everything goes under -Root; PATH and system settings are not changed.
# Rollback: delete -Root (and .mcp.json to drop the planner). The game does not depend on any of it.
param([string]$Root = $(if ($env:TT_TOOLCHAIN) { $env:TT_TOOLCHAIN } else { 'D:\TerribleTransitCo\toolchain' }), [switch]$SkipNpm)
$ErrorActionPreference = 'Stop'
$lock = Get-Content "$PSScriptRoot\toolchain.lock.json" -Raw | ConvertFrom-Json
$src = Join-Path $Root 'wrong-nebula\src'
New-Item -ItemType Directory -Force $src, "$Root\tmp", "$Root\dl\rustup" | Out-Null
$env:TEMP = "$Root\tmp"; $env:TMP = "$Root\tmp"
$env:RUSTUP_HOME = "$Root\rust\rustup"; $env:CARGO_HOME = "$Root\rust\cargo"
$env:npm_config_cache = "$Root\npm-cache"; $env:GIT_LFS_SKIP_SMUDGE = '1'

function Invoke-Checked([string]$Exe, [string[]]$Arguments) {
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Exe $($Arguments -join ' ') failed with exit code $LASTEXITCODE" }
}

$cargo = "$env:CARGO_HOME\bin\cargo.exe"
if (-not (Test-Path $cargo)) {
    $init = "$Root\dl\rustup\rustup-init.exe"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest $lock.rust.rustup_init_url -OutFile $init -UseBasicParsing
    # rustup-init is updated upstream; a mismatch means "review the new installer, then update the lock file".
    if ((Get-FileHash $init -Algorithm SHA256).Hash.ToLower() -ne $lock.rust.rustup_init_sha256) { throw 'rustup-init hash differs from the pinned value' }
    Invoke-Checked $init @('-y', '--no-modify-path', '--profile', 'minimal', '--default-host', $lock.rust.host, '--default-toolchain', $lock.rust.channel)
}

foreach ($tool in $lock.tools.PSObject.Properties) {
    $dir = Join-Path $src $tool.Name
    if (-not (Test-Path $dir)) { Invoke-Checked git @('-c', 'maintenance.auto=false', 'clone', '--quiet', "$($lock.base_url)$($tool.Name).git", $dir) }
    $head = (git -C $dir rev-parse HEAD)
    if ($head -ne $tool.Value.commit) { Invoke-Checked git @('-C', $dir, '-c', 'advice.detachedHead=false', 'checkout', '--quiet', $tool.Value.commit) }
    if ($tool.Value.build -eq 'cargo') { Invoke-Checked $cargo @("+$($lock.rust.channel)", 'build', '--release', '--locked', '--manifest-path', "$dir\Cargo.toml") }
    if ($tool.Value.build -eq 'npm' -and -not $SkipNpm) { Invoke-Checked npm.cmd @('ci', '--ignore-scripts', '--no-audit', '--no-fund', '--prefix', $dir) }
    Write-Host "OK $($tool.Name) @ $($tool.Value.commit.Substring(0,8))"
}
Write-Host 'Now run: python Tools/AssetPipeline/verify_toolchain.py'
