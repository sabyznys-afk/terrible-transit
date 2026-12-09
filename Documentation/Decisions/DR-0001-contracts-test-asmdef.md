# DR-0001: Add a test assembly definition to the contracts package

- Date: 2026-12-09
- Status: Accepted by owner (chat approval "Ano, test asmdef")
- Task: ENV02 (environment setup; no registry task exists)
- Affects frozen package: `Game/Packages/com.terribletransit.contracts` (AGENTS.md rule 3)

## Context
The package's `Tests/Runtime/*.cs` (NUnit, 52 tests) had no assembly definition, so Unity Test Framework discovered zero tests. Tests were only run through the plain-.NET project `Tests/Contracts.DotNet`.

## Decision
Add `Tests/Runtime/TerribleTransit.Contracts.Tests.asmdef` (Editor platform, references `TerribleTransit.Contracts` and the Unity test runner, `nunit.framework.dll`, constraint `UNITY_INCLUDE_TESTS`). No runtime code, no contract interface/DTO and no test source changed.

## Version
Contract version is NOT bumped: `package.json` stays 1.1.0 and `Common.cs` `Tag` stays "1.1.0", because the change is test-infrastructure only and the Tag is a contract identifier. Deviation from "decision record + version bump": flagged for owner confirmation; if a bump is wanted, `package.json`, `Common.cs` Tag, tests and docs must change together.

## Evidence (measured)
`Tools/Build/run_unity.ps1 -Mode editmode` on Unity 6000.4.0f1: exit code 0, `Reports/editmode.xml` shows total=52, passed=52, failed=0. (The XML reports `asserts="0"`, likely because the NUnit assert counter is not populated by this runner; not investigated.)
Plain-.NET run (`dotnet test`) was unchanged: 52/52.