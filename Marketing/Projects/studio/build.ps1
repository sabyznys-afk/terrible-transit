$p = Start-Process -FilePath 'C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe' -ArgumentList '-batchmode','-quit','-projectPath','C:\tt-studio\Game','-executeMethod','TerribleTransit.Build.BuildScript.BuildWindows64','-logFile','C:\tt-studio\build.log' -PassThru
$p.PriorityClass = 'BelowNormal'
$p.WaitForExit()
"unity exit $($p.ExitCode)"
