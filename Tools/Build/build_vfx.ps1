param([string]$UnityExe = $env:UNITY_EXE, [switch]$SkipMaterials)
# G08/G02: regenerates the VFX prefabs (from Documentation/VFX_CATALOGUE.json) and the toon materials by running the editor builders headless,
# then runs the coverage script with --require-prefabs. Everything it makes is a CANDIDATE awaiting owner approval.
# UNITY_EXE must be set (path to Unity.exe); no licence data is stored in the repo. The shaders must compile first: run -Mode compile once if unsure.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$py = if (Get-Command python -ErrorAction SilentlyContinue) { 'python' } else { 'python3' }
& $py (Join-Path $here 'make_vfx_catalogue.py') --check
if ($LASTEXITCODE -ne 0) { Write-Error 'VFX_CATALOGUE.json is stale: run Tools/Build/make_vfx_catalogue.py'; exit 1 }
# A07: compile first. The builders look the toon shader up by name, and a fresh checkout has not imported it yet (the lookup then fails for every effect).
& (Join-Path $here 'run_unity.ps1') -Mode compile -UnityExe $UnityExe
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if (-not $SkipMaterials) {
  & (Join-Path $here 'run_unity.ps1') -Mode execute -UnityExe $UnityExe -ExecuteMethod 'TerribleTransit.EditorTools.ToonKitBuilder.BuildMaterialsBatch'
  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
& (Join-Path $here 'run_unity.ps1') -Mode execute -UnityExe $UnityExe -ExecuteMethod 'TerribleTransit.EditorTools.VfxPrefabBuilder.BuildAllBatch'
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $py (Join-Path $here '..\Validation\vfx_coverage.py') --require-prefabs
exit $LASTEXITCODE
