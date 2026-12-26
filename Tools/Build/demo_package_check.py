#!/usr/bin/env python3
"""K08: what a public demo build (Stage 1, 5 shifts) must contain, exclude and keep off by default. No Unity, no build.

Checks the repository (source, project settings, localisation tables, routes) and, with --build DIR, a finished demo folder.
Usage: python Tools/Build/demo_package_check.py [--build DIR] [--estimate] [--self-test]
  --estimate   also run Tests/DemoMinutes.DotNet (MODEL minutes of the five shifts, needs dotnet)
Exit 1 when a check fails. SKIPPED checks are listed; nothing here proves the demo is fun or that a build runs."""
import os, pathlib, re, shutil, subprocess, sys

R = pathlib.Path(__file__).resolve().parents[2]
G = R / "Game"
SCRIPTS = G / "Assets/Scripts"
results = []


def check(name, ok, detail=""):
    results.append((name, ok, detail))


def read(p):
    try:
        return pathlib.Path(p).read_text(encoding="utf-8", errors="replace")
    except OSError:
        return None


def has(path, pattern, flags=0):
    t = read(path)
    return t is not None and re.search(pattern, t, flags) is not None


def repo_checks():
    plan = SCRIPTS / "Levels/DemoPlan.cs"
    check("demo-plan-exists", plan.exists(), str(plan.relative_to(R)))
    check("demo-switch-is-not-a-tt-switch", has(plan, r'Switch\s*=\s*"-demo"'), 'Switch must be "-demo" (a -tt switch marks automated runs)')
    check("demo-is-five-shifts", has(plan, r"Shifts\s*=\s*5\b"))
    # off by default: the define is only in the demo build entry, never in the project's own settings
    ps = read(G / "ProjectSettings/ProjectSettings.asset") or ""
    check("tt-demo-not-in-project-settings", "TT_DEMO" not in ps, "TT_DEMO must only come from BuildScript.BuildWindows64Demo")
    bs = SCRIPTS.parent / "Editor/BuildScript.cs"
    check("demo-build-entry", has(bs, r'BuildWindows64Demo\(\).*"TT_DEMO"'), "BuildScript.BuildWindows64Demo passes TT_DEMO")
    check("demo-build-own-folder", has(bs, r'"Build/Demo/'), "the demo is built into Build/Demo, not over the full build")
    check("full-build-has-no-define", not has(bs, r'BuildWindows64\(\)\s*=>\s*Player\([^;]*TT_DEMO'), "BuildWindows64 must not carry TT_DEMO")
    check("demo-scene-in-build", (G / "Assets/Scenes/Demo.unity").exists())
    # gates the game already enforces (DemoEdition.WiredToday rows)
    menu = SCRIPTS / "Game/MenuController.cs"
    check("gate-multiplayer", has(menu, r"DemoMode\)\s*items\.RemoveAll\([^;]*\"host\"[^;]*\"join\""), "host and join removed in demo mode")
    check("gate-free-driving", has(menu, r"if\s*\(!_game\.DemoMode\)\s*items\.Add\(MenuFlow\.A\(\"level\.free\""), "free driving entry hidden in demo mode")
    lv = SCRIPTS / "Game/DemoGameLevels.cs"
    check("gate-level-count", has(lv, r"LevelCount\s*=>\s*DemoMode\s*\?\s*DemoPlan\.Shifts"))
    check("gate-select-level", has(lv, r"DemoMode\s*&&\s*\(level\s*<\s*1\s*\|\|\s*level\s*>\s*LevelCount\)"))
    check("gate-demo-save-folder", has(SCRIPTS / "Game/DemoGame.cs", r"DemoMode\s*\?\s*CompanyStorage\.ForDemo\(\)"), "the demo keeps its own company folder, so a full save is not touched")
    game = SCRIPTS / "Game/DemoGame.cs"
    # -tt hooks are dropped in a demo: the game reads the command line through DemoEdition.CommandLine
    check("gate-tt-hooks-game", has(game, r"DemoEdition\.CommandLine\(") and not has(game, r"GetCommandLineArgs\(\)\.(Any|Contains)"), "DemoGame must not read raw -tt arguments")
    check("gate-tt-hooks-rigs", has(game, r"if\s*\(!DemoMode\)\s*AttachAutomationRigs\(") and has(game, r"DemoMode\s*\?\s*null\s*:\s*SmokeRun\.RequestedFolder\(\)"), "shot, measurement and smoke rigs are not attached in a demo")
    check("gate-tt-hooks-net", has(SCRIPTS / "Game/NetPlay.cs", r"void Automate\(float dt\)\s*\{\s*if\s*\(Game\.DemoMode\)\s*return;"), "-ttNet host|join is ignored in a demo")
    # policy file and its tests
    ed = SCRIPTS / "Levels/DemoEdition.cs"
    check("demo-edition-policy", ed.exists())
    check("demo-edition-meta", (SCRIPTS / "Levels/DemoEdition.cs.meta").exists())
    # every feature the demo leaves out is asked of DemoEdition where the game offers it
    depot = SCRIPTS / "Game/DepotController.cs"
    live = SCRIPTS / "Game/DemoGameLive.cs"
    check("gate-contract-board", has(lv, r"ContractsOpen\s*=>\s*DemoAllows\(DemoFeature\.ContractBoard\)"))
    check("gate-route-list", has(menu, r"DemoAllows\(DemoFeature\.RouteSelect\)[^;]*\bitems\.Add\(MenuFlow\.I\(\"routes\"") and has(depot, r"DemoAllows\(DemoFeature\.RouteSelect\)"), "title row and depot route board")
    check("gate-buses", has(menu, r"BusAllowed\(") and has(depot, r"BusAllowed\(") and has(live, r"!BusAllowed\(bus\)") and has(SCRIPTS / "Game/DemoGame.cs", r"!BusAllowed\(ShiftBus\)"), "garage, depot bus bay, purchase and the bus driven")
    check("gate-upgrades", has(menu, r"DemoAllows\(DemoFeature\.Upgrades\)") and has(live, r"!DemoAllows\(DemoFeature\.Upgrades\)"), "upgrades page and purchase")
    # routes of stage 1 baked and present
    for folder in ("RouteA_DowntownLoop", "RouteB_HillRoad"):
        d = G / "Assets/Routes/Stage1" / folder
        n = len(list(d.glob("*.yaml"))) if d.exists() else 0
        check("stage1-route-" + folder, n >= 12, f"{n} chunks (K02 delivers 12 per route)")
    # localisation of the demo's own line in all 8 tables
    tables = sorted((G / "Assets/UI/Localization/Tables").glob("*.txt"))
    miss = [t.name for t in tables if not has(t, r"^level\.result\.demo_done\b", re.M)]
    check("demo-done-line-in-8-tables", len(tables) == 8 and not miss, f"{len(tables)} tables, missing in {miss}")
    check("licences-file", (R / "THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md").exists(), "must ship (or be summarised in credits)")
    # the 5 shifts' estimate is covered by a test
    check("demo-plan-tests", (SCRIPTS / "Levels/Tests/EditMode/DemoPlanTests.cs").exists() and (SCRIPTS / "Levels/Tests/EditMode/DemoEditionTests.cs").exists())
    check("demo-bot-test", (SCRIPTS / "Game/Tests/PlayMode/DemoPlaythroughBotPlayModeTests.cs").exists(), "PlayMode bot (needs Unity, not run here)")


EXCLUDE_DIRS = ["AI", "Reports", "Documentation", "Tests", "Tools", ".claude", ".git", "Candidates"]
EXCLUDE_EXT = [".cs", ".csproj", ".pdb", ".blend", ".psd", ".md", ".py", ".ps1"]


def build_checks(folder):
    b = pathlib.Path(folder)
    if not b.exists():
        check("build-folder", False, f"{b} does not exist (nothing was built by this script)")
        return
    exe = b / "TerribleTransit.exe"
    check("build-exe", exe.exists())
    check("build-data-folder", (b / "TerribleTransit_Data").exists())
    bad = []
    for p in b.rglob("*"):
        rel = p.relative_to(b)
        if any(part in EXCLUDE_DIRS for part in rel.parts) or (p.is_file() and p.suffix.lower() in EXCLUDE_EXT):
            bad.append(str(rel))
    check("build-excludes-dev-files", not bad, f"found {bad[:5]}" if bad else "no AI/Reports/Documentation/Tests/Tools/sources")
    check("build-no-secrets", not any(p.name.lower() in (".env", "credentials.json") for p in b.rglob("*")))
    # a demo build has no -demo switch need: TT_DEMO is compiled in, which cannot be seen from outside; say so
    results.append(("build-tt-demo-compiled-in", None, "NOT CHECKABLE from the folder: run it once and see five levels only"))


def estimate():
    if not shutil.which("dotnet"):
        results.append(("demo-minutes-estimate", None, "SKIPPED: dotnet not installed"))
        return
    p = subprocess.run(["dotnet", "run", "-c", "Release", "--project", str(R / "Tests/DemoMinutes.DotNet/DemoMinutes.csproj"), "--", "--runs", "40"],
                       cwd=R, capture_output=True, text=True)
    out = (p.stdout + p.stderr).strip()
    print(out)
    check("demo-minutes-estimate (MODEL)", p.returncode == 0, (out.splitlines() or [""])[-1])


def self_test():
    ok = True
    # a fake demo folder with a source file must be caught
    import tempfile
    with tempfile.TemporaryDirectory() as d:
        pathlib.Path(d, "TerribleTransit.exe").write_text("x")
        pathlib.Path(d, "TerribleTransit_Data").mkdir()
        pathlib.Path(d, "Tools").mkdir()
        results.clear(); build_checks(d)
        caught = any(n == "build-excludes-dev-files" and not o for n, o, _ in results)
        ok &= caught
        shutil.rmtree(pathlib.Path(d, "Tools"))
        results.clear(); build_checks(d)
        ok &= all(o in (True, None) for _, o, _ in results)
    results.clear(); build_checks(str(R / "no_such_build_folder"))
    ok &= any(not o for _, o, _ in results)
    print("demo_package_check self-test " + ("ok" if ok else "FAILED"))
    return 0 if ok else 1


def main(argv):
    if "--self-test" in argv:
        return self_test()
    repo_checks()
    if "--build" in argv:
        build_checks(argv[argv.index("--build") + 1])
    else:
        results.append(("build-folder", None, "SKIPPED: no --build DIR given (no build exists to check)"))
    if "--estimate" in argv:
        estimate()
    failed = 0
    for n, o, d in results:
        tag = "PASS" if o else "SKIP" if o is None else "FAIL"
        failed += o is False
        print(f"{tag}  {n}  {d}")
    print(f"{len(results)} checks, {failed} failed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
