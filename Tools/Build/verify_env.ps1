# Verifies the build machine can do the job. Exit code = number of failed checks. Does not install anything.
$req = @{ git='git --version'; lfs='git lfs version'; dotnet='dotnet --list-sdks'; python='python --version' }
$bad = 0; foreach ($k in $req.Keys) { $o = cmd /c "$($req[$k]) 2>&1"; if ($LASTEXITCODE -ne 0) { Write-Host "FAIL $k"; $bad++ } else { Write-Host "OK   $k : $($o | Select-Object -First 1)" } }
if (-not $env:UNITY_EXE -or -not (Test-Path $env:UNITY_EXE)) { Write-Host 'FAIL UNITY_EXE'; $bad++ } else { Write-Host "OK   UNITY_EXE $env:UNITY_EXE" }
exit $bad
