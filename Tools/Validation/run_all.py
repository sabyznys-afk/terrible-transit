#!/usr/bin/env python3
"""Run every check that needs no Unity, independent checks in parallel.

  python Tools/Validation/run_all.py [--tier full|fast] [--base REF] [--jobs N] [--list]

full (default): every check below. fast: the static Python checks, plus only the dotnet and audio checks whose inputs differ
from REF (default: the merge base with origin/main or main; --base HEAD = uncommitted work only). A changed file that is
not .cs, .md or .meta and not a localization table or bus layout, or anything that cannot be worked out, runs everything.
Exit 0 only when every selected check passed. A failure, timeout, crash or missing tool exits 1 (a missing tool is
reported as SKIP). A check the fast tier did not select is reported as SKIP "not affected" and does not fail the run.
Output of each check: Reports/run_all_logs/<tier>/<name>.log. Machine-readable result: Reports/run_all_<tier>.json.
Do not start two runs on one working tree: they would share the dotnet bin/obj folders."""
import argparse, concurrent.futures as futures, datetime, json, os, pathlib, posixpath, re, shutil, signal, subprocess, sys, threading, time
import xml.etree.ElementTree as ET

R = pathlib.Path(__file__).resolve().parents[2]; V = R/"Tools/Validation"
DEFAULT_LIMIT = 1800   # seconds, for checks without their own limit
CHECKS = []

# what the slow audio checks read; the fast tier skips them when nothing of this differs
AUDIO_INPUTS = ("Tools/Audio/", "Game/Assets/Audio/", "Documentation/AUDIO.md")
# data folders whose changes the fast tier can attribute to the projects that read files of that type
DATA_FOLDERS = ("Game/Assets/UI/Localization/Tables/", "Game/Assets/Layout/")

def add(name, cmd, limit=DEFAULT_LIMIT, after=None, reuses=False, tool=None, project=None, inputs=None):
    """after: name of a check that must have finished first (it reads or reuses what that one writes).
    reuses: it runs what `after` built, so it fails without running when `after` did not pass (the build may be stale).
    project (folder or csproj) / inputs (path prefixes): what decides whether the fast tier runs this check (neither: always)."""
    CHECKS.append(dict(name=name, cmd=cmd, limit=limit, after=after, reuses=reuses, tool=tool, project=project, inputs=inputs))

def py(name, script, *args, **kw): add(name, [sys.executable, str(R/script)] + list(args), **kw)
def dotnet_test(name, project, limit=DEFAULT_LIMIT):
    # -v q alone names no failing test: the minimal console logger prints each failure with its message and stack
    add(name, ["dotnet", "test", str(R/project), "--nologo", "-v", "q", "--logger", "console;verbosity=minimal"], limit=limit, tool="dotnet", project=project)

# schedule_v3.py rewrites v3_schedule.json, which check_plan.py and calibrate_throughput.py read: they come after it
py("schedule", "Tools/Validation/schedule_v3.py", "--check")
py("skills", "Tools/Validation/validate_skills.py")
py("plan-consistency", "Tools/Validation/check_plan.py", after="schedule")
py("hardcoded-text-selftest", "Tools/Validation/check_hardcoded_text.py", "--self-test")
py("hardcoded-text-lint", "Tools/Validation/check_hardcoded_text.py")
py("economy-sim-smoke", "Tools/Simulation/economy_sim.py", "--help")
py("asset-naming-selftest", "Tools/Validation/check_asset_naming.py", "--self-test")
py("asset-naming-lint", "Tools/Validation/check_asset_naming.py")
py("achievement-facts-selftest", "Tools/Validation/check_achievement_facts.py", "--self-test")  # E08
py("achievement-facts", "Tools/Validation/check_achievement_facts.py", "--quiet")  # E08: a new fact without a producer fails
py("economy-gate-selftest", "Tools/Simulation/economy_gate_test.py")
py("economy-gate", "Tools/Simulation/economy_sim.py", "--gate", "--seed", "1")  # E01, balance data DR-0007 (provisional)
py("throughput-calibration-selftest", "Tools/Validation/calibrate_throughput.py", "--self-test", after="schedule")
py("content-validate-selftest", "Tools/Validation/validate_content.py", "--self-test")  # J11
py("content-validate", "Tools/Validation/validate_content.py", "--strict")  # J11: the baseline is empty, every issue fails
dotnet_test("contracts-dotnet", "Tests/Contracts.DotNet/Contracts.Tests.csproj")
dotnet_test("free-contracts-dotnet", "Tests/Levels.DotNet/Levels.Tests.csproj")  # K06 property tests
# E01: the 20 levels through the campaign simulator; the pass-rate table is printed, a level outside its band fails
BALANCE = "Tests/Balance.DotNet/Balance.csproj"
add("level-balance-sim", ["dotnet", "run", "-c", "Release", "--project", str(R/BALANCE)], tool="dotnet", project=BALANCE)
add("level-balance-gate-selftest", ["dotnet", "run", "-c", "Release", "--no-build", "--project", str(R/BALANCE), "--", "--self-test"],
    after="level-balance-sim", reuses=True, tool="dotnet", project=BALANCE)  # --no-build
# E09: stuck-shift and 1000-shift chaos tests on the real shift logic
dotnet_test("recovery-dotnet", "Tests/Recovery.DotNet/Recovery.Tests.csproj", limit=900)  # E09, J06 (1000 bot shifts, ~10 s)
# E02/E03/E05: economy property tests (1e6 shifts) and meta gate tables
for n, proj in (("economy-dotnet", "Tests/Economy.DotNet"), ("meta-dotnet", "Tests/Meta.DotNet"), ("events-dotnet", "Tests/Events.DotNet"), ("roadgraph-dotnet", "Tests/RoadGraph.DotNet")):  # DR-0029
    dotnet_test(n, proj)
# Integrated 2026-12-17 (a07-rejoin). All run on ubuntu with Python 3.11 / .NET 8.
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
    py(n, "Tools/Validation/" + a[0], *a[1:])
py("chunk-authoring-selftest", "Tools/Routes/author_chunk.py", "--self-test")  # K01
add("chunk-samples-headless", [sys.executable, str(R/"Tools/Routes/author_chunk.py"), "verify-samples"],
    limit=900, tool="dotnet", project="Tools/Routes/RouteBake/RouteBake.csproj")  # K01: 3 sample chunks, no Unity
for n, a in (("audio-catalogue-selftest", ["build_catalogue.py", "--self-test"]), ("audio-catalogue-fresh", ["build_catalogue.py", "--check"]),
             ("music-stems-selftest", ["make_music.py", "--self-test"]), ("music-stems-verify", ["make_music.py", "--verify"]),
             ("audio-synth-selftest", ["make_candidates.py", "--self-test"]), ("audio-candidates-verify", ["make_candidates.py", "--verify"]),
             ("audio-loudness-selftest", ["check_loudness.py", "--self-test"]), ("audio-loudness", ["check_loudness.py"]), ("audio-emitters-selftest", ["check_emitters.py", "--self-test"]), ("audio-emitters", ["check_emitters.py"])):  # H05
    py(n, "Tools/Audio/" + a[0], *a[1:], inputs=AUDIO_INPUTS if a[0] in ("make_music.py", "make_candidates.py", "check_loudness.py") else None)
for n, proj in (("save-dotnet", "Tests/Save.DotNet/Save.Tests.csproj"), ("achievements-dotnet", "Tests/Achievements.DotNet/Achievements.Tests.csproj"), ("audio-dotnet", "Tests/Audio.DotNet/Audio.Tests.csproj"),
             ("stations-assignment-dotnet", "Tests/Stations.DotNet/Stations.Assignment.Tests.csproj"), ("ui-hud-dotnet", "Tests/UiHud.DotNet/UiHud.Tests.csproj"), ("tutorial-dotnet", "Tests/Tutorial.DotNet/Tutorial.Tests.csproj"),
             ("cosmetics-dotnet", "Tests/Cosmetics.DotNet/Cosmetics.Tests.csproj"), ("music-dotnet", "Tests/Music.DotNet/Music.Tests.csproj"),
             ("platform-dotnet", "Tests/Platform.DotNet/Platform.Tests.csproj")):  # E06 (200 process kills, ~20 s), E08, H02
    dotnet_test(n, proj, limit=900)
py("asset-budget", "Tools/Validation/asset_budget.py")  # G04: bus triangle, material and size budgets
for n, a in (("asset-licence-selftest", ["check_asset_licence_log.py", "--self-test"]), ("asset-licence-log", ["check_asset_licence_log.py"]),  # G13: coverage lint, NOT legal review
             ("j13-soak-selftest", ["check_j13_soak_log.py", "--self-test"]), ("rc-report-selftest", ["rc_report.py", "--self-test"]),
             ("crew-rig-selftest", ["check_crew_rig.py", "--self-test"]), ("crew-rig", ["check_crew_rig.py"])):  # J13 (the real soak log needs a player run), J07/J08
    py(n, "Tools/Validation/" + a[0], *a[1:])
py("test-results-selftest", "Tools/Validation/check_test_results.py", "--self-test")  # J01 (run_unity.ps1 uses it)
py("player-smoke-selftest", "Tools/Validation/player_smoke.py", "--self-test")  # J01 (the real smoke needs a built player)
py("ci-workflows-selftest", "Tools/Validation/check_ci_workflows.py", "--self-test")  # J01
py("ci-workflows", "Tools/Validation/check_ci_workflows.py")


# ---------- fast tier: which dotnet projects can a changed file affect ----------

def glob_regex(pattern):
    parts = re.split(r"(\*\*/|\*\*|\*|\?)", pattern)
    wild = {"**/": "(?:.*/)?", "**": ".*", "*": "[^/]*", "?": "[^/]"}
    return re.compile("".join(wild.get(p, re.escape(p)) for p in parts) + r"\Z")

def project_sources(project):
    """Repository-relative patterns of what a project (folder or csproj) compiles, its project references included."""
    path = R/project
    if path.is_dir():
        found = list(path.glob("*.csproj"))
        if len(found) != 1: raise ValueError(f"{project}: expected one csproj")
        path = found[0]
    folder = path.parent.relative_to(R).as_posix()
    root = ET.parse(path).getroot()
    patterns = []
    if (root.findtext(".//EnableDefaultCompileItems") or "").strip().lower() != "false": patterns.append(folder + "/**/*.cs")
    for item in root.iter():
        for include in (item.get("Include") or "").split(";"):
            include = include.strip().replace("\\", "/")
            if not include or item.tag not in ("Compile", "None", "Content", "EmbeddedResource", "ProjectReference"): continue
            if "$(" in include: raise ValueError(f"{project}: cannot resolve {include}")
            target = posixpath.normpath(posixpath.join(folder, include))
            patterns += project_sources(target) if item.tag == "ProjectReference" else [target]
    return patterns

def reads_extension(patterns, ext):
    """True when a compiled source names files of this extension in a string ("*.cs"): it may read them at run time."""
    literal = re.compile(re.escape(ext) + '"')
    for p in patterns:
        base = p.split("*")[0]
        files = [R/p] if "*" not in p else [f for f in (R/base).rglob("*.cs") if glob_regex(p).match(f.relative_to(R).as_posix())]
        if any(f.suffix == ".cs" and f.is_file() and literal.search(f.read_text(encoding="utf-8", errors="replace")) for f in files): return True
    return False

def affected_projects(changed):
    """(set of affected project names, None), or (None, why everything must run)."""
    try:
        sources = {c["project"]: project_sources(c["project"]) for c in CHECKS if c["project"]}
        hit = set()
        readers = {}
        for f in changed:
            ext = posixpath.splitext(f)[1].lower()
            if ext == ".meta": continue
            if ext not in (".cs", ".md") and not f.startswith(DATA_FOLDERS):
                return None, f"{f} is not a .cs, .md or .meta file and not in a known data folder"
            if ext not in readers: readers[ext] = {p for p, s in sources.items() if reads_extension(s, ext)}
            compiled = {p for p, s in sources.items() if any(glob_regex(x).match(f) for x in s)}
            if ext == ".cs" and not compiled and not f.startswith("Game/"): return None, f"no project compiles {f}"
            hit |= compiled | readers[ext]
        return hit, None
    except (OSError, ValueError, ET.ParseError) as e:
        return None, str(e)

def git(*args):
    try: p = subprocess.run(["git", "-c", "core.quotepath=off", *args], cwd=R, capture_output=True, text=True, encoding="utf-8", timeout=120)
    except (OSError, subprocess.SubprocessError): return None
    return p.stdout if p.returncode == 0 else None

def changed_files(base):
    """(files that differ from the base commit, including uncommitted and untracked ones, base commit), or (None, None)."""
    if base is None:
        base = next((x.strip() for x in (git("merge-base", "HEAD", ref) for ref in ("origin/main", "main")) if x), None)
    if not base: return None, None
    commit = git("rev-parse", "--verify", base + "^{commit}")
    diff = git("diff", "--name-only", "--no-renames", "-z", base, "--")
    new = git("ls-files", "--others", "--exclude-standard", "-z")
    if commit is None or diff is None or new is None: return None, None
    return sorted({f for f in (diff + new).split("\0") if f}), commit.strip()


# ---------- running ----------

running = {}; running_lock = threading.Lock(); stopping = threading.Event()
TEST_SUMMARY = re.compile(r"(?:Passed|Failed|Skipped)!\s+-\s+Failed:\s*(\d+), Passed:\s*(\d+), Skipped:\s*(\d+), Total:\s*(\d+)")

def kill_tree(p):
    try:
        if os.name == "nt": subprocess.run(["taskkill", "/T", "/F", "/PID", str(p.pid)], capture_output=True)
        else: os.killpg(p.pid, signal.SIGKILL)
    except OSError: pass

def run_check(check, logs, stale=False):
    """Run one check. Output goes to a file, not a pipe: a build server left behind by dotnet would hold a pipe open."""
    log = logs/(check["name"] + ".log")
    out = dict(name=check["name"], status="FAIL", seconds=0.0, exit_code=None, reason="", tests=None, log=log.relative_to(R).as_posix(), last_line="")
    start = time.monotonic()
    if check["tool"] and not shutil.which(check["tool"]):
        out.update(status="SKIP", reason=check["tool"] + " not installed", log=None); return out
    if stale:
        out.update(reason=check["after"] + " did not pass: its build may be stale", log=None); return out
    env = dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en", PYTHONUNBUFFERED="1")
    with open(log, "wb") as f:
        try:
            p = subprocess.Popen(check["cmd"], cwd=R, stdin=subprocess.DEVNULL, stdout=f, stderr=subprocess.STDOUT, env=env, start_new_session=os.name != "nt")
        except OSError as e:
            out["reason"] = f"could not start: {e}"; f.write(out["reason"].encode()); return out
        with running_lock: running[p.pid] = p
        if stopping.is_set(): kill_tree(p)
        try:
            out["exit_code"] = p.wait(timeout=check["limit"])
        except subprocess.TimeoutExpired:
            kill_tree(p)
            out["reason"] = "TIMEOUT after %d s" % check["limit"]
            try: p.wait(timeout=60)
            except subprocess.TimeoutExpired: out["reason"] += " (process did not exit)"
        finally:
            with running_lock: running.pop(p.pid, None)
    out["seconds"] = round(time.monotonic() - start, 1)
    text = log.read_text(encoding="utf-8", errors="replace").strip()
    out["last_line"] = text.splitlines()[-1].strip() if text else ""
    if not out["reason"]:
        if out["exit_code"] == 0: out["status"] = "PASS"
        else: out["reason"] = f"exit code {out['exit_code']}"
    found = TEST_SUMMARY.findall(text)
    if found:
        out["tests"] = dict(zip(("failed", "passed", "skipped", "total"), (sum(int(x[i]) for x in found) for i in range(4))))
    if check["cmd"][:2] == ["dotnet", "test"] and out["status"] == "PASS" and not (out["tests"] and out["tests"]["passed"]):
        out.update(status="FAIL", reason="dotnet test exited 0 but reports no passed test")
    return out

def show(result):
    detail = result["reason"] if result["status"] != "PASS" else result["last_line"]
    return f"{result['status']}  {result['name']}  ({result['seconds']:.1f} s)  {detail}"

def run_checks(checks, jobs, logs, results):
    names = {c["name"] for c in checks}
    # dotnet checks are the long ones: start them first
    waiting = sorted(checks, key=lambda c: c["tool"] is None)
    pool = futures.ThreadPoolExecutor(max_workers=jobs); active = {}
    try:
        while waiting or active:
            for c in list(waiting):
                if len(active) >= jobs: break
                if c["after"] in names and c["after"] not in results: continue
                stale = c["reuses"] and results.get(c["after"], {}).get("status") != "PASS"
                waiting.remove(c); active[pool.submit(run_check, c, logs, stale)] = c
            if not active: raise RuntimeError("checks wait for each other: " + ", ".join(c["name"] for c in waiting))
            done, _ = futures.wait(active, return_when=futures.FIRST_COMPLETED)
            for future in done:
                c = active.pop(future)
                try: r = future.result()
                except Exception as e:   # the runner itself broke on this check: never a pass
                    r = dict(name=c["name"], status="FAIL", seconds=0.0, exit_code=None, reason=f"runner error: {e!r}", tests=None, log=None, last_line="")
                results[c["name"]] = r
                print(show(r), flush=True)
                # the whole output of a failure, and the balance pass-rate table always
                if r["log"] and (r["status"] == "FAIL" or c["name"] == "level-balance-sim"):
                    print(f"----- {c['name']} output -----\n{(R/r['log']).read_text(encoding='utf-8', errors='replace').rstrip()}\n----- end of {c['name']} -----", flush=True)
    except KeyboardInterrupt:
        stopping.set()
        with running_lock: left = list(running.values())
        for p in left: kill_tree(p)
        raise
    finally:
        pool.shutdown(wait=True, cancel_futures=True)

def main(argv):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--tier", choices=("full", "fast"), default="full")
    ap.add_argument("--base", help="fast tier: compare with this commit")
    ap.add_argument("--jobs", type=int, default=min(6, max(1, (os.cpu_count() or 2) // 2)), help="checks at the same time (default: half the cores, at most 6)")
    ap.add_argument("--list", action="store_true", help="print what would run, run nothing")
    a = ap.parse_args(argv)
    if a.jobs < 1: ap.error("--jobs must be at least 1")
    sys.stdout.reconfigure(errors="replace")

    selected, base, changed, why_all = CHECKS, None, None, None
    if a.tier == "fast":
        changed, base = changed_files(a.base)
        if changed is None: why_all = "the changed files cannot be determined"
        else:
            hit, why_all = affected_projects(changed)
            if hit is not None:
                selected = [c for c in CHECKS if (c["project"] in hit if c["project"] else
                                                  not c["inputs"] or any(f.startswith(c["inputs"]) for f in changed))]
        note = f"all checks, because {why_all}" if why_all else f"{len(selected)} of {len(CHECKS)} checks"
        print(f"fast tier against {base or '?'}: {len(changed or [])} changed files, {note}", flush=True)
    chosen = {c["name"] for c in selected}
    if a.list:
        for c in CHECKS: print(("RUN " if c["name"] in chosen else "-   ") + c["name"])
        return 0

    reports = R/"Reports"; logs = reports/"run_all_logs"/a.tier; report = reports/f"run_all_{a.tier}.json"
    logs.mkdir(parents=True, exist_ok=True)
    report.unlink(missing_ok=True)   # an interrupted run must not leave the previous result behind
    for c in CHECKS: (logs/(c["name"] + ".log")).unlink(missing_ok=True)
    head, branch, dirty = git("rev-parse", "HEAD"), git("rev-parse", "--abbrev-ref", "HEAD"), git("status", "--porcelain")
    started = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"); start = time.monotonic()
    results = {}
    try: run_checks(selected, a.jobs, logs, results)
    except KeyboardInterrupt:
        print("interrupted: not a result"); return 130
    total = round(time.monotonic() - start, 1)
    for c in CHECKS:
        if c["name"] not in chosen:
            results[c["name"]] = dict(name=c["name"], status="SKIP", seconds=0.0, exit_code=None, reason="not affected", tests=None, log=None, last_line="")
    ordered = [results[c["name"]] for c in CHECKS]
    ok = all(results[c["name"]]["status"] == "PASS" for c in selected)

    print(f"\n===== summary ({a.tier} tier, {a.jobs} jobs) =====")
    for r in ordered: print(show(r))
    counts = {s.lower(): sum(r["status"] == s for r in ordered) for s in ("PASS", "FAIL", "SKIP")}
    tests = {k: sum(r["tests"][k] for r in ordered if r["tests"]) for k in ("failed", "passed", "skipped", "total")}
    print(f"{'OK' if ok else 'FAILED'}: {counts['pass']} passed, {counts['fail']} failed, {counts['skip']} skipped of {len(ordered)} checks; "
          f"dotnet tests {tests['passed']} passed, {tests['failed']} failed, {tests['skipped']} skipped; {total:.1f} s")
    report.write_text(json.dumps(dict(ok=ok, tier=a.tier, jobs=a.jobs, started=started, seconds=total,
        git=dict(sha=(head or "").strip() or None, branch=(branch or "").strip() or None, dirty=None if dirty is None else bool(dirty.strip())),
        fast=dict(base=base, changed=changed, ran_everything_because=why_all) if a.tier == "fast" else None,
        counts=counts, tests=tests, checks=ordered), indent=1), encoding="utf-8")
    print(f"report: {report.relative_to(R).as_posix()}")
    return 0 if ok else 1

if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
