param([ValidateSet('compile','editmode','playmode','build')][string]$Mode = 'compile', [string]$Project = "$PSScriptRoot\..\..\Game", [string]$UnityExe = $env:UNITY_EXE)
# UNITY_EXE must be set on the runner (path to Unity.exe of 6000.3.x). No licence data is stored in the repo.
if (-not $UnityExe -or -not (Test-Path $UnityExe)) { Write-Error 'UNITY_EXE not set or not found'; exit 3 }
$log = "$PSScriptRoot\..\..\Reports\unity_$Mode.log"; New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$common = @('-batchmode','-nographics','-projectPath',$Project,'-logFile',$log,'-quit')
switch ($Mode) {
  'compile'  { & $UnityExe @common }
  'editmode' { & $UnityExe -batchmode -nographics -projectPath $Project -runTests -testPlatform EditMode -testResults "$PSScriptRoot\..\..\Reports\editmode.xml" -logFile $log }
  'playmode' { & $UnityExe -batchmode -projectPath $Project -runTests -testPlatform PlayMode -testResults "$PSScriptRoot\..\..\Reports\playmode.xml" -logFile $log }
  'build'    { & $UnityExe @common -executeMethod TerribleTransit.Build.BuildScript.BuildWindows64 }
}
$code = $LASTEXITCODE; Write-Host "Unity exit code: $code (log: $log)"; if (Select-String -Path $log -Pattern 'error CS' -Quiet) { Write-Host 'Compiler errors found'; if ($code -eq 0) { $code = 2 } }; exit $code
