# Package versions (T002)

Source: `Game/Packages/manifest.json` and `Game/Packages/packages-lock.json` as of 2026-12-16 (branch integrate/f02, base main 3cf8d36). Read from files; not checked against a running editor.

Editor: Unity **6000.4.0f1** (revision 8cf496087c8f), from `Game/ProjectSettings/ProjectVersion.txt`.

## Direct dependencies (manifest.json, all pinned to exact versions)
| Package | Version | Source (lock) |
|---|---|---|
| com.unity.netcode.gameobjects | 2.10.0 | registry |
| com.unity.inputsystem | 1.19.0 | registry |
| com.unity.localization | 1.5.8 | registry |
| com.unity.render-pipelines.universal | 17.4.0 | builtin |
| com.unity.test-framework | 1.6.0 | builtin |
| com.unity.modules.animation, audio, imgui, jsonserialize, particlesystem, physics, physics2d, ui, uielements | 1.0.0 | builtin |
| com.terribletransit.contracts | file:com.terribletransit.contracts | embedded (also listed in `testables`) |

## Transitive dependencies (packages-lock.json, depth > 0)
| Package | Version | Source |
|---|---|---|
| com.unity.addressables | 2.9.1 | registry |
| com.unity.burst | 1.8.28 | registry |
| com.unity.collections | 6.4.0 | builtin |
| com.unity.ext.nunit | 2.0.5 | builtin |
| com.unity.mathematics | 1.3.3 | registry |
| com.unity.nuget.mono-cecil | 1.11.6 | registry |
| com.unity.nuget.newtonsoft-json | 3.2.2 | registry |
| com.unity.profiling.core | 1.0.3 | registry |
| com.unity.render-pipelines.core | 17.4.0 | builtin |
| com.unity.render-pipelines.universal-config | 17.4.0 | builtin |
| com.unity.scriptablebuildpipeline | 2.6.1 | registry |
| com.unity.searcher | 4.9.4 | registry |
| com.unity.shadergraph | 17.4.0 | builtin |
| com.unity.test-framework.performance | 3.2.0 | registry |
| com.unity.transport | 2.6.0 | registry |
| com.unity.ugui | 2.0.0 | builtin |
| com.unity.modules.assetbundle, hierarchycore, imageconversion, terrain, unitywebrequest, unitywebrequestassetbundle | 1.0.0 | builtin |

## Status of the three key packages (from a text search of Game/Assets, 2026-12-16)
- **Netcode for GameObjects 2.10.0**: installed and pinned. No `.cs` or `.asmdef` under Game/Assets references `Unity.Netcode`; game networking currently goes through the project's own contracts/WireFormat layer. NGO is effectively unused by game code.
- **Input System 1.19.0**: installed. Used by one file, `Game/Assets/Scripts/Stations/Input/InputSystemInputService.cs`. `activeInputHandler: 0` in ProjectSettings.asset (0 = legacy Input Manager only in Unity's encoding); whether that file is compiled in or behind a define was not checked here.
- **Localization 1.5.8**: installed. No `.cs` references `UnityEngine.Localization`; player text uses the project's own tables in `Game/Assets/UI/Localization/Tables/*.txt`.

## Evidence
- Versions above: read from the files (measured).
- **CI-run evidence: MISSING.** No recorded run of `unity.yml` (`run_unity.ps1 -Mode compile`) on the self-hosted runner exists. T002 acceptance ("Unity batchmode compile exits 0 on CI") is not met until the runner is registered (see GITHUB_AND_DEVOPS_GUIDE.md section 10) and a run link is recorded here.
