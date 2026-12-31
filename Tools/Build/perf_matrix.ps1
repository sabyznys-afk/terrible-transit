#requires -Version 5.1
<#
Performance matrix on a built player: every scenario, three runs each, medians.
  powershell -File Tools/Build/perf_matrix.ps1 -Exe <player.exe> -Out <folder> [-OldExe <earlier player.exe>] [-Runs 3] [-Only empty,night]
With -OldExe the two builds alternate, so other load on the PC falls on both. An earlier build ignores switches it does not know
(-ttPerfScenario), so compare its brake, swerve and damaged rows with that in mind: the script marks them.
Writes one json and log per run, matrix.csv (medians), matrix.json and census.csv (triangles by category and, from the
engine's counter, with and without shadows and mirrors). Exit 1 when any run gave no result.
The compare_* rows switch one thing off in the same build: -Only full,compare_nosplit,compare_nomirrors,compare_noshadows
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$OldExe,
    [int]$Runs = 3,
    [int]$Seconds = 30,
    [string[]]$Only,
    [int]$Width = 1920,
    [int]$Height = 1080
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

# 14 aboard is a normal load, 26 is the city bus's capacity (DemoShift), 40 is the old stress load kept for comparison.
$matrix = [ordered]@{
    empty       = @('-ttPerfRiders', '0')
    normal      = @('-ttPerfRiders', '14')
    full        = @('-ttPerfRiders', '26')
    stress40    = @('-ttPerfRiders', '40')
    ragdolls    = @('-ttPerfRiders', '26', '-ttPerfFalls')
    day_cycle   = @('-ttPerfRiders', '26', '-ttPerfDay')
    night       = @('-ttPerfRiders', '26', '-ttWeather', 'night')
    rain        = @('-ttPerfRiders', '26', '-ttWeather', 'rain')
    hard_brake  = @('-ttPerfRiders', '26', '-ttPerfScenario', 'brake')
    sharp_turns = @('-ttPerfRiders', '26', '-ttPerfScenario', 'swerve')
    damaged     = @('-ttPerfRiders', '26', '-ttPerfScenario', 'damaged')
    life        = @('-ttPerfRiders', '26', '-ttPerfLife')
    compare_nosplit   = @('-ttPerfRiders', '26', '-ttPerfNoSplit')
    compare_nomirrors = @('-ttPerfRiders', '26', '-ttPerfNoMirrors')
    compare_noshadows = @('-ttPerfRiders', '26', '-ttPerfNoShadows')
    compare_noprewarm = @('-ttPerfRiders', '26', '-ttPerfFalls', '-ttPerfNoPrewarm')
}
# "-Only a,b" arrives as one string when the script is started with -File
if ($Only) { $Only = $Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ } }
$names = @($matrix.Keys | Where-Object { -not $Only -or $Only -contains $_ })
if (-not $names) { throw "No scenario matches -Only. Known: $($matrix.Keys -join ', ')" }
$builds = [ordered]@{ new = (Resolve-Path $Exe).Path }
if ($OldExe) { $builds = [ordered]@{ old = (Resolve-Path $OldExe).Path; new = (Resolve-Path $Exe).Path } }

$results = @{}
$missing = 0
foreach ($run in 1..$Runs) {
    foreach ($name in $names) {
        foreach ($build in $builds.Keys) {
            $id = "${build}_${name}_run$run"
            $json = Join-Path $Out "$id.json"
            if (Test-Path $json) { Remove-Item $json }
            $argsList = @('-screen-width', "$Width", '-screen-height', "$Height", '-screen-fullscreen', '0',
                '-ttPerf', "`"$json`"", '-ttPerfSeconds', "$Seconds", '-logFile', "`"$(Join-Path $Out "$id.log")`"") + $matrix[$name]
            $p = Start-Process -FilePath $builds[$build] -ArgumentList $argsList -PassThru
            if (-not $p.WaitForExit(($Seconds + 150) * 1000)) { Stop-Process -Id $p.Id -Force; Write-Output "$id timed out" }
            if (Test-Path $json) {
                if (-not $results.ContainsKey("$build/$name")) { $results["$build/$name"] = @() }
                $results["$build/$name"] += Get-Content $json -Raw | ConvertFrom-Json
                Write-Output "$id ok"
            } else { $missing++; Write-Output "$id gave no result" }
        }
    }
}

function Get-Median($values) {
    $v = @($values | Where-Object { $null -ne $_ } | Sort-Object)
    if (-not $v.Count) { return $null }
    if ($v.Count % 2) { return $v[[int](($v.Count - 1) / 2)] }
    return ($v[$v.Count / 2 - 1] + $v[$v.Count / 2]) / 2
}

$rows = foreach ($name in $names) {
    foreach ($build in $builds.Keys) {
        $r = @($results["$build/$name"])
        if (-not $results.ContainsKey("$build/$name")) { continue }
        $row = [ordered]@{ scenario = $name; build = $build; runs = $r.Count }
        foreach ($f in 'meanMs', 'p50Ms', 'p95Ms', 'p99Ms', 'maxMs', 'setPass', 'batches', 'drawCalls', 'triangles', 'trianglesP50', 'trianglesP95', 'trianglesP99', 'memoryBytes', 'gfxMemoryBytes',
                'framesOver17Ms', 'framesOver25Ms', 'framesOver33Ms', 'firstFallFrameMs', 'laterFallFrameMsMedian', 'laterFallFrameMsMax', 'passengers', 'passengerModels', 'falls', 'metresDriven', 'hardStops', 'peakDecelMps2', 'health') {
            $row[$f] = Get-Median ($r | ForEach-Object { $_.$f })
        }
        # a build without the scenario switch drove the plain cruise instead
        $row['note'] = if ($matrix[$name] -contains '-ttPerfScenario' -and -not $r[0].PSObject.Properties['scenario']) { 'scenario not in this build' } else { '' }
        [pscustomobject]$row
    }
}
if ($rows) {
    $rows | Export-Csv (Join-Path $Out 'matrix.csv') -NoTypeInformation -Encoding utf8
    $rows | ConvertTo-Json | Out-File (Join-Path $Out 'matrix.json') -Encoding utf8
    $rows | Format-Table scenario, build, runs, meanMs, p50Ms, p95Ms, p99Ms, maxMs, trianglesP50, triangles, note -AutoSize | Out-String -Width 220
    $census = foreach ($key in $results.Keys | Sort-Object) {
        $build, $name = $key -split '/', 2
        $of = @($results[$key] | Where-Object { $_.census })
        if (-not $of.Count) { continue }
        foreach ($total in 'all', 'noMirrors', 'noShadows', 'noShadowsNoMirrors') {
            [pscustomobject][ordered]@{ scenario = $name; build = $build; category = "(whole view: $total)"
                triangles = Get-Median ($of | ForEach-Object { $_.census.$total }); withoutShadows = $null; shadows = $null }
        }
        foreach ($category in ($of | ForEach-Object { $_.census.categories.name } | Sort-Object -Unique)) {
            $c = @($of | ForEach-Object { $_.census.categories } | Where-Object { $_.name -eq $category })
            [pscustomobject][ordered]@{ scenario = $name; build = $build; category = $category; triangles = Get-Median ($c.triangles)
                withoutShadows = Get-Median ($c.withoutShadows); shadows = Get-Median ($c.shadows) }
        }
    }
    if ($census) { $census | Export-Csv (Join-Path $Out 'census.csv') -NoTypeInformation -Encoding utf8 }
}
if ($missing) { Write-Output "$missing run(s) gave no result"; exit 1 }
