#!/usr/bin/env python3
"""Run every check that needs no Unity. Exit 1 if any fails. Honest output: lists skipped checks."""
import subprocess, sys, pathlib, shutil, os, signal
R = pathlib.Path(__file__).resolve().parents[2]; V = R/"Tools/Validation"; res = []
def run(name, cmd, cwd=R, limit=None):
    """limit: seconds; past it the whole process tree (dotnet, test host, save writer) is killed and the check fails."""
    p = subprocess.Popen(cmd, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, start_new_session=os.name != "nt")
    try: out, err = p.communicate(timeout=limit)
    except subprocess.TimeoutExpired:
        if os.name == "nt": subprocess.run(["taskkill", "/T", "/F", "/PID", str(p.pid)], capture_output=True)
        else: os.killpg(p.pid, signal.SIGKILL)
        p.communicate(); res.append((name, False, ["TIMEOUT after %d s" % limit])); return False
    res.append((name, p.returncode == 0, (out + err).strip().splitlines()[-1:] or [""])); return p.returncode == 0
run("schedule", [sys.executable, str(V/"schedule_v3.py"), "--check"])
run("skills", [sys.executable, str(V/"validate_skills.py")])
run("plan-consistency", [sys.executable, str(V/"check_plan.py")])
run("hardcoded-text-selftest", [sys.executable, str(R/"Tools/Validation/check_hardcoded_text.py"), "--self-test"])
run("hardcoded-text-lint", [sys.executable, str(R/"Tools/Validation/check_hardcoded_text.py")])
run("economy-sim-smoke", [sys.executable, str(R/"Tools/Simulation/economy_sim.py"), "--help"])
run("asset-naming-selftest", [sys.executable, str(V/"check_asset_naming.py"), "--self-test"])
run("asset-naming-lint", [sys.executable, str(V/"check_asset_naming.py")])
run("achievement-facts-selftest", [sys.executable, str(V/"check_achievement_facts.py"), "--self-test"])  # E08
run("achievement-facts", [sys.executable, str(V/"check_achievement_facts.py"), "--quiet"])  # E08: a new fact without a producer fails
run("economy-gate-selftest", [sys.executable, str(R/"Tools/Simulation/economy_gate_test.py")])
run("economy-gate", [sys.executable, str(R/"Tools/Simulation/economy_sim.py"), "--gate", "--seed", "1"])  # E01, balance data DR-0007 (provisional)
run("throughput-calibration-selftest", [sys.executable, str(V/"calibrate_throughput.py"), "--self-test"])
run("content-validate-selftest", [sys.executable, str(V/"validate_content.py"), "--self-test"])  # J11
run("content-validate", [sys.executable, str(V/"validate_content.py"), "--strict"])  # J11: the baseline is empty, every issue fails
if shutil.which("dotnet"): run("contracts-dotnet", ["dotnet", "test", str(R/"Tests/Contracts.DotNet/Contracts.Tests.csproj"), "--nologo", "-v", "q"])
else: res.append(("contracts-dotnet", None, ["SKIPPED: dotnet not installed"]))
if shutil.which("dotnet"): run("free-contracts-dotnet", ["dotnet", "test", str(R/"Tests/Levels.DotNet/Levels.Tests.csproj"), "--nologo", "-v", "q"])  # K06 property tests
else: res.append(("free-contracts-dotnet", None, ["SKIPPED: dotnet not installed"]))
if shutil.which("dotnet"):  # E01: the 20 levels through the campaign simulator; the pass-rate table is printed, a level outside its band fails
    p = subprocess.run(["dotnet", "run", "-c", "Release", "--project", str(R/"Tests/Balance.DotNet/Balance.csproj")], cwd=R, capture_output=True, text=True)
    out = (p.stdout + p.stderr).strip(); print(out); res.append(("level-balance-sim", p.returncode == 0, out.splitlines()[-1:] or [""]))
    run("level-balance-gate-selftest", ["dotnet", "run", "-c", "Release", "--no-build", "--project", str(R/"Tests/Balance.DotNet/Balance.csproj"), "--", "--self-test"])
else: res.append(("level-balance-sim", None, ["SKIPPED: dotnet not installed"]))
# E09: stuck-shift and 1000-shift chaos tests on the real shift logic
if shutil.which("dotnet"): run("recovery-dotnet", ["dotnet", "test", str(R/"Tests/Recovery.DotNet/Recovery.Tests.csproj"), "--nologo", "-v", "q"], limit=900)  # E09, J06 (1000 bot shifts, ~10 s)
else: res.append(("recovery-dotnet", None, ["SKIPPED: dotnet not installed"]))
# E02/E03/E05: economy property tests (1e6 shifts) and meta gate tables
for n, proj in (("economy-dotnet", "Tests/Economy.DotNet"), ("meta-dotnet", "Tests/Meta.DotNet"), ("events-dotnet", "Tests/Events.DotNet"), ("roadgraph-dotnet", "Tests/RoadGraph.DotNet")):  # DR-0029
    if shutil.which("dotnet"): run(n, ["dotnet", "test", str(R/proj), "--nologo", "-v", "q"])
    else: res.append((n, None, ["SKIPPED: dotnet not installed"]))
# Integrated 2026-12-17 (a07-rejoin): pure-Python checks first, then the dotnet projects. All run on ubuntu with Python 3.11 / .NET 8.
for n, a in (("save-fixtures-selftest", ["check_save_fixtures.py", "--self-test"]), ("save-fixtures", ["check_save_fixtures.py"]),  # J09
             ("harness-users-selftest", ["harness_users.py", "--self-test"]), ("harness-users", ["harness_users.py"]),  # J02
             ("perf-gate-selftest", ["perf_gate.py", "--self-test"]),  # J05 (the real flight needs the self-hosted runner)
             ("font-sizes-selftest", ["check_font_sizes.py", "--self-test"]), ("font-sizes", ["check_font_sizes.py"]),  # F07 (legibility script only)
             ("accessibility-static-selftest", ["check_accessibility_static.py", "--self-test"]), ("accessibility-static", ["check_accessibility_static.py"]),  # F05 (flash scan + caption/controls table parity)
             ("b08-soak-report-selftest", ["check_b08_soak_report.py", "--self-test"]),  # B08 (the report itself needs Unity: exit 2 = not run, not a pass)
             ("audio-coverage-selftest", ["audio_coverage.py", "--self-test"]), ("audio-coverage", ["audio_coverage.py", "--check-catalogue"]),
             ("station-hud-selftest", ["check_station_hud.py", "--self-test"]), ("station-hud", ["check_station_hud.py"]),
             ("station-matrix-selftest", ["check_station_matrix.py", "--self-test"]), ("station-matrix", ["check_station_matrix.py"]),  # C05 (code table vs docs table drift)  # F03 (static legibility only; needs the visual review)
             ("vfx-coverage-selftest", ["vfx_coverage.py", "--self-test"]), ("vfx-coverage", ["vfx_coverage.py", "--require-strings", "--require-prefabs"]),  # G08/G02/E04 (data and committed prefabs; their looks need Unity)
             ("cosmetics-selftest", ["check_cosmetics.py", "--self-test"]), ("cosmetics-validate", ["check_cosmetics.py"])):  # G09  # H02/H04
    run(n, [sys.executable, str(V/a[0])] + a[1:])
run("chunk-authoring-selftest", [sys.executable, str(R/"Tools/Routes/author_chunk.py"), "--self-test"])  # K01
if shutil.which("dotnet"): run("chunk-samples-headless", [sys.executable, str(R/"Tools/Routes/author_chunk.py"), "verify-samples"], limit=900)  # K01: 3 sample chunks, no Unity
else: res.append(("chunk-samples-headless", None, ["SKIPPED: dotnet not installed"]))
for n, a in (("audio-catalogue-selftest", ["build_catalogue.py", "--self-test"]), ("audio-catalogue-fresh", ["build_catalogue.py", "--check"]),
             ("music-stems-selftest", ["make_music.py", "--self-test"]), ("music-stems-verify", ["make_music.py", "--verify"]),
             ("audio-synth-selftest", ["make_candidates.py", "--self-test"]), ("audio-candidates-verify", ["make_candidates.py", "--verify"]),
             ("audio-loudness-selftest", ["check_loudness.py", "--self-test"]), ("audio-loudness", ["check_loudness.py"]), ("audio-emitters-selftest", ["check_emitters.py", "--self-test"]), ("audio-emitters", ["check_emitters.py"])):  # H05
    run(n, [sys.executable, str(R/"Tools/Audio"/a[0])] + a[1:])
for n, proj in (("save-dotnet", "Tests/Save.DotNet/Save.Tests.csproj"), ("achievements-dotnet", "Tests/Achievements.DotNet/Achievements.Tests.csproj"), ("audio-dotnet", "Tests/Audio.DotNet/Audio.Tests.csproj"),
             ("stations-assignment-dotnet", "Tests/Stations.DotNet/Stations.Assignment.Tests.csproj"), ("ui-hud-dotnet", "Tests/UiHud.DotNet/UiHud.Tests.csproj"), ("tutorial-dotnet", "Tests/Tutorial.DotNet/Tutorial.Tests.csproj"),
             ("cosmetics-dotnet", "Tests/Cosmetics.DotNet/Cosmetics.Tests.csproj"), ("music-dotnet", "Tests/Music.DotNet/Music.Tests.csproj"),
             ("platform-dotnet", "Tests/Platform.DotNet/Platform.Tests.csproj")):  # E06 (200 process kills, ~20 s), E08, H02
    if shutil.which("dotnet"): run(n, ["dotnet", "test", str(R/proj), "--nologo", "-v", "q"], limit=900)
    else: res.append((n, None, ["SKIPPED: dotnet not installed"]))
run("asset-budget", [sys.executable, str(V/"asset_budget.py")])  # G04: bus triangle, material and size budgets
for n, a in (("asset-licence-selftest", ["check_asset_licence_log.py", "--self-test"]), ("asset-licence-log", ["check_asset_licence_log.py"]),  # G13: coverage lint, NOT legal review
             ("j13-soak-selftest", ["check_j13_soak_log.py", "--self-test"]), ("rc-report-selftest", ["rc_report.py", "--self-test"]),
             ("crew-rig-selftest", ["check_crew_rig.py", "--self-test"]), ("crew-rig", ["check_crew_rig.py"])):  # J13 (the real soak log needs a player run), J07/J08
    run(n, [sys.executable, str(V/a[0])] + a[1:])
run("test-results-selftest", [sys.executable, str(V/"check_test_results.py"), "--self-test"])  # J01 (run_unity.ps1 uses it)
run("player-smoke-selftest", [sys.executable, str(V/"player_smoke.py"), "--self-test"])  # J01 (the real smoke needs a built player)
run("ci-workflows-selftest", [sys.executable, str(V/"check_ci_workflows.py"), "--self-test"])  # J01
run("ci-workflows", [sys.executable, str(V/"check_ci_workflows.py")])
for n, ok, last in res: print(f"{'PASS' if ok else 'SKIP' if ok is None else 'FAIL'}  {n}  {last[0] if last else ''}")
sys.exit(0 if all(ok is not False for _, ok, _ in res) else 1)
