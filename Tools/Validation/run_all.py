#!/usr/bin/env python3
"""Run every check that needs no Unity. Exit 1 if any fails. Honest output: lists skipped checks."""
import subprocess, sys, pathlib, shutil
R = pathlib.Path(__file__).resolve().parents[2]; V = R/"Tools/Validation"; res = []
def run(name, cmd, cwd=R):
    p = subprocess.run(cmd, cwd=cwd, capture_output=True, text=True); res.append((name, p.returncode == 0, (p.stdout + p.stderr).strip().splitlines()[-1:] or [""])); return p.returncode == 0
run("schedule", [sys.executable, str(V/"schedule_v3.py"), "--check"])
run("skills", [sys.executable, str(V/"validate_skills.py")])
run("plan-consistency", [sys.executable, str(V/"check_plan.py")])
run("hardcoded-text-selftest", [sys.executable, str(R/"Tools/Validation/check_hardcoded_text.py"), "--self-test"])
run("hardcoded-text-lint", [sys.executable, str(R/"Tools/Validation/check_hardcoded_text.py")])
run("economy-sim-smoke", [sys.executable, str(R/"Tools/Simulation/economy_sim.py"), "--help"])
run("asset-naming-selftest", [sys.executable, str(V/"check_asset_naming.py"), "--self-test"])
run("asset-naming-lint", [sys.executable, str(V/"check_asset_naming.py")])
run("economy-gate-selftest", [sys.executable, str(R/"Tools/Simulation/economy_gate_test.py")])
run("economy-gate", [sys.executable, str(R/"Tools/Simulation/economy_sim.py"), "--gate", "--seed", "1"])  # E01, balance data DR-0007 (provisional)
run("throughput-calibration-selftest", [sys.executable, str(V/"calibrate_throughput.py"), "--self-test"])
run("content-validate-selftest", [sys.executable, str(V/"validate_content.py"), "--self-test"])  # J11
run("content-validate", [sys.executable, str(V/"validate_content.py")])  # J11: new issues fail; known ones are in content_baseline.txt
if shutil.which("dotnet"): run("contracts-dotnet", ["dotnet", "test", str(R/"Tests/Contracts.DotNet/Contracts.Tests.csproj"), "--nologo", "-v", "q"])
else: res.append(("contracts-dotnet", None, ["SKIPPED: dotnet not installed"]))
for n, ok, last in res: print(f"{'PASS' if ok else 'SKIP' if ok is None else 'FAIL'}  {n}  {last[0] if last else ''}")
sys.exit(0 if all(ok is not False for _, ok, _ in res) else 1)
