param([ValidateSet('compile','editmode','playmode','build','execute','bake-routes')][string]$Mode = 'compile', [string]$Project = "$PSScriptRoot\..\..\Game", [string]$UnityExe = $env:UNITY_EXE,
      [string]$ExecuteMethod = '')
# execute: runs -ExecuteMethod <Namespace.Class.Method> headless. bake-routes (K01): runs RouteTool.BakeSamples and checks that 3 baked sample chunks were (re)written.
# UNITY_EXE must be set on the runner (path to Unity.exe). No licence data is stored in the repo.
# Unity.exe is a GUI-subsystem program: calling it with & returns immediately, so we use Start-Process and wait on the process to get the real exit code.
if (-not $UnityExe -or -not (Test-Path $UnityExe)) { Write-Error 'UNITY_EXE not set or not found'; exit 3 }
$reports = (New-Item -ItemType Directory -Force "$PSScriptRoot\..\..\Reports").FullName
$log = Join-Path $reports "unity_$Mode.log"
$projectFull = (Resolve-Path $Project).Path
$q = { param($v) '"' + $v + '"' }
$common = @('-batchmode', '-projectPath', (& $q $projectFull), '-logFile', (& $q $log))
switch ($Mode) {
  'compile'  { $args = $common + @('-nographics', '-quit') }
  'editmode' { $args = $common + @('-nographics', '-runTests', '-testPlatform', 'EditMode', '-testResults', (& $q (Join-Path $reports 'editmode.xml'))) }
  'playmode' { $args = $common + @('-runTests', '-testPlatform', 'PlayMode', '-testResults', (& $q (Join-Path $reports 'playmode.xml'))) }
  'execute'  { if (-not $ExecuteMethod) { Write-Error '-ExecuteMethod is required for -Mode execute'; exit 3 }; $args = $common + @('-nographics', '-quit', '-executeMethod', $ExecuteMethod) }
  'bake-routes' { $args = $common + @('-nographics', '-quit', '-executeMethod', 'TerribleTransit.Routes.Editor.RouteTool.BakeSamples') }
  'build'    { $args = $common + @('-nographics', '-quit', '-executeMethod', 'TerribleTransit.Build.BuildScript.BuildWindows64') }
}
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
exit $code