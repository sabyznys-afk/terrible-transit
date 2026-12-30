param([ValidateSet('compile','editmode','playmode','build','demo','execute','bake-routes')][string]$Mode = 'compile', [string]$Project = "$PSScriptRoot\..\..\Game", [string]$UnityExe = $env:UNITY_EXE,
      [string]$ExecuteMethod = '',
      [string]$TestFilter = '', [string]$TestCategory = '', [string]$AssemblyNames = '')
# editmode/playmode: exit 6 when the results XML is missing or no test passed (needs python on PATH: Tools/Validation/check_test_results.py).
# build/demo: the player goes to Game/Build and Game/Build/Demo; exit 6 when the exe is not there afterwards.
# execute: runs -ExecuteMethod <Namespace.Class.Method> headless. bake-routes (K01): runs RouteTool.BakeSamples and checks that 3 baked sample chunks were (re)written.
# -TestFilter / -TestCategory / -AssemblyNames (editmode/playmode only) go to Unity's -testFilter / -testCategory / -assemblyNames; separate several
# values with ';'. A filtered run writes <mode>.filtered.xml, so it is not taken for a full run; a filter that matches nothing fails (exit 6).
# One editor per project: exit 7 when another editor or another run of this script holds the project.
# UNITY_EXE must be set on the runner (path to Unity.exe). No licence data is stored in the repo.
# Unity.exe is a GUI-subsystem program: calling it with & returns immediately, so we use Start-Process and wait on the process to get the real exit code.
if (-not $UnityExe -or -not (Test-Path $UnityExe)) { Write-Error 'UNITY_EXE not set or not found'; exit 3 }
$filters = [ordered]@{ '-testFilter' = $TestFilter; '-testCategory' = $TestCategory; '-assemblyNames' = $AssemblyNames }
$filtered = @($filters.Values | Where-Object { $_ }).Count -gt 0
if ($filtered -and $Mode -notin 'editmode', 'playmode') { Write-Error "test filters need -Mode editmode or playmode, not $Mode"; exit 3 }
foreach ($v in $filters.Values) { if ($v -match '"') { Write-Error 'a test filter must not contain a double quote'; exit 3 } }
$reports = (New-Item -ItemType Directory -Force "$PSScriptRoot\..\..\Reports").FullName
$log = Join-Path $reports "unity_$Mode.log"
$projectFull = (Resolve-Path $Project).Path
$q = { param($v) '"' + $v + '"' }
# Never two editors on one project. Checked before anything of an earlier run is removed.
$md5 = [Security.Cryptography.MD5]::Create()
$key = [BitConverter]::ToString($md5.ComputeHash([Text.Encoding]::UTF8.GetBytes($projectFull.TrimEnd('\').ToLowerInvariant()))).Replace('-', '')
$mutex = New-Object Threading.Mutex($false, "Global\TerribleTransit-Unity-$key")
try { $owned = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $owned = $true }
if (-not $owned) { Write-Host "Another run_unity.ps1 is using $projectFull"; exit 7 }
function Stop-Run([string]$why, [int]$exitCode) { Write-Host $why; $mutex.ReleaseMutex(); exit $exitCode }
$lock = Join-Path $projectFull 'Temp\UnityLockfile'
if (Test-Path $lock) {
  # an open editor holds this file; a file left by a crash can be opened
  try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Close() } catch { Stop-Run "A Unity editor has $projectFull open ($lock is held)" 7 }
}
$pattern = '(?i)-projectpath\s+"?' + [regex]::Escape($projectFull.TrimEnd('\')) + '\\?("|\s|$)'
$editors = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -and ($_.CommandLine -replace '/', '\') -match $pattern })
if ($editors.Count) { Stop-Run "A Unity process (PID $($editors[0].ProcessId)) already uses $projectFull" 7 }
$common = @('-batchmode', '-projectPath', (& $q $projectFull), '-logFile', (& $q $log))
$results = if ($Mode -in 'editmode', 'playmode') { Join-Path $reports $(if ($filtered) { "$Mode.filtered.xml" } else { "$Mode.xml" }) }
# outputs of an earlier run must not be read as this run's
foreach ($old in @($log, $results)) {
  if ($old -and (Test-Path $old)) { Remove-Item -Force $old; if (Test-Path $old) { Stop-Run "cannot remove the old $old" 3 } }
}
switch ($Mode) {
  'compile'  { $args = $common + @('-nographics', '-quit') }
  'editmode' { $args = $common + @('-nographics', '-runTests', '-testPlatform', 'EditMode', '-testResults', (& $q $results)) }
  'playmode' { $args = $common + @('-runTests', '-testPlatform', 'PlayMode', '-testResults', (& $q $results)) }
  'execute'  { if (-not $ExecuteMethod) { Stop-Run '-ExecuteMethod is required for -Mode execute' 3 }; $args = $common + @('-nographics', '-quit', '-executeMethod', $ExecuteMethod) }
  'bake-routes' { $args = $common + @('-nographics', '-quit', '-executeMethod', 'TerribleTransit.Routes.Editor.RouteTool.BakeSamples') }
  'build'    { $args = $common + @('-nographics', '-quit', '-executeMethod', 'TerribleTransit.Build.BuildScript.BuildWindows64') }
  'demo'     { $args = $common + @('-nographics', '-quit', '-executeMethod', 'TerribleTransit.Build.BuildScript.BuildWindows64Demo') }
}
foreach ($f in $filters.GetEnumerator()) { if ($f.Value) { $args += @($f.Key, (& $q $f.Value)) } }
# Not -Wait: that also waits for every descendant, and Unity leaves build servers behind (dotnet.exe), which hung the script.
$started = Get-Date
$p = Start-Process -FilePath $UnityExe -ArgumentList $args -PassThru
$null = $p.Handle; $p.WaitForExit()
$code = $p.ExitCode
Write-Host "Unity exit code: $code (log: $log)"
if (Test-Path $log) {
  if (Select-String -Path $log -Pattern 'error CS' -Quiet) { Write-Host 'Compiler errors found'; if ($code -eq 0) { $code = 2 } }
} else { Write-Host 'No Unity log was written'; if ($code -eq 0) { $code = 4 } }
if ($Mode -eq 'bake-routes') {
  $baked = @(Get-ChildItem -Path (Join-Path $projectFull 'Assets\Routes\Samples\baked') -Filter '*.chunk.yaml' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $started.AddSeconds(-2) })
  Write-Host "Baked sample chunks written this run: $($baked.Count) (expected 3)"
  if ($baked.Count -ne 3 -and $code -eq 0) { $code = 5 }
}
if ($results) {
  # fails closed: no python, no results file or nothing passed is a failed run even when Unity says 0
  $checked = $false
  if (Get-Command python -ErrorAction SilentlyContinue) {
    & python "$PSScriptRoot\..\Validation\check_test_results.py" $results
    $checked = $LASTEXITCODE -eq 0
  } else { Write-Host 'python not found: the test results cannot be checked' }
  if (-not $checked -and $code -eq 0) { $code = 6 }
}
if ($Mode -in 'build', 'demo') {
  $built = Join-Path $projectFull $(if ($Mode -eq 'demo') { 'Build\Demo\TerribleTransit.exe' } else { 'Build\TerribleTransit.exe' })
  if (-not (Test-Path $built)) { Write-Host "No player at $built"; if ($code -eq 0) { $code = 6 } }
}
$mutex.ReleaseMutex()
exit $code