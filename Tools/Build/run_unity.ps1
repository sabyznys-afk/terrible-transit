param([ValidateSet('compile','editmode','playmode','build')][string]$Mode = 'compile', [string]$Project = "$PSScriptRoot\..\..\Game", [string]$UnityExe = $env:UNITY_EXE)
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
  'build'    { $args = $common + @('-nographics', '-quit', '-executeMethod', 'TerribleTransit.Build.BuildScript.BuildWindows64') }
}
# Not -Wait: that also waits for every descendant, and Unity leaves build servers behind (dotnet.exe), which hung the script.
$p = Start-Process -FilePath $UnityExe -ArgumentList $args -PassThru
$null = $p.Handle; $p.WaitForExit()
$code = $p.ExitCode
Write-Host "Unity exit code: $code (log: $log)"
if (Test-Path $log) {
  if (Select-String -Path $log -Pattern 'error CS' -Quiet) { Write-Host 'Compiler errors found'; if ($code -eq 0) { $code = 2 } }
} else { Write-Host 'No Unity log was written'; if ($code -eq 0) { $code = 4 } }
exit $code