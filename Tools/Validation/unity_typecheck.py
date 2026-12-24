#!/usr/bin/env python3
"""Compile every asmdef of the Unity project with plain `dotnet build` against a copy of Unity's reference DLLs.
No Unity licence or editor is needed. It checks that the C# compiles and respects asmdef references; it does NOT run anything.
Usage: unity_typecheck.py --refs DIR [--out DIR]   (DIR holds any tree containing UnityEditor.dll, the module DLLs and package DLLs)
Exit 0 all assemblies compile, 1 errors."""
import argparse, json, pathlib, subprocess, sys, re
ROOT = pathlib.Path(__file__).resolve().parents[2]; GAME = ROOT / "Game"
DEFINES = "UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_STANDALONE;UNITY_STANDALONE_WIN;UNITY_INCLUDE_TESTS;ENABLE_LEGACY_INPUT_MANAGER;UNITY_2021_3_OR_NEWER;UNITY_2022_2_OR_NEWER;UNITY_2023_1_OR_NEWER;UNITY_6000_0_OR_NEWER;UNITY_6000_3_OR_NEWER;UNITY_6000_4_OR_NEWER;UNITY_5_3_OR_NEWER;DEBUG;UNITY_ASSERTIONS"

def project(name, sources, dlls, projrefs):
    items = "".join(f'<Compile Include="{s}" />' for s in sources)
    refs = "".join(f'<Reference Include="{d.stem}"><HintPath>{d}</HintPath><Private>false</Private></Reference>' for d in dlls)
    prj = "".join(f'<ProjectReference Include="../{p}/{p}.csproj" />' for p in projrefs)
    return f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>netstandard2.1</TargetFramework><LangVersion>9.0</LangVersion>
<AssemblyName>{name}</AssemblyName><EnableDefaultItems>false</EnableDefaultItems><DefineConstants>{DEFINES}</DefineConstants><AllowUnsafeBlocks>false</AllowUnsafeBlocks>
<NoWarn>CS0618;CS0649;CS0414;CS1701;CS1702;MSB3277</NoWarn></PropertyGroup><ItemGroup>{items}{refs}{prj}</ItemGroup></Project>"""

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--refs", required=True); ap.add_argument("--out"); ap.add_argument("--run-tests", action="store_true", help="also run EditMode test assemblies under plain dotnet; tests that need the engine are counted as NEEDS-UNITY"); ap.add_argument("--only", default="", help="run only the test assemblies whose name contains this"); a = ap.parse_args()
    out = pathlib.Path(a.out or ROOT / ".typecheck").resolve(); out.mkdir(parents=True, exist_ok=True)  # inside the repo: tests search upwards for the repo root
    dlls = {d.name: d.resolve() for d in pathlib.Path(a.refs).rglob("*.dll") if not d.name.startswith("TerribleTransit") and not d.name.startswith("Assembly-CSharp")}
    if "UnityEditor.dll" not in dlls: print("UnityEditor.dll not found under --refs"); return 1
    engine = [d for n, d in sorted(dlls.items()) if n != "nunit.framework.dll"]; nunit = [dlls["nunit.framework.dll"]] if "nunit.framework.dll" in dlls else []
    defs = {}
    for f in sorted(list(GAME.glob("Assets/**/*.asmdef")) + list(GAME.glob("Packages/**/*.asmdef"))):
        d = json.loads(f.read_text(encoding="utf-8-sig")); defs[d["name"]] = (f.parent, d)
    dirs = sorted((p for p, _ in defs.values()), key=lambda p: -len(p.parts))
    sources = {n: [] for n in defs}; loose = []
    by_dir = {p: n for n, (p, _) in defs.items()}
    for cs in sorted(list(GAME.glob("Assets/**/*.cs")) + list(GAME.glob("Packages/**/*.cs"))):
        owner = next((by_dir[p] for p in dirs if p in cs.parents), None)
        (sources[owner] if owner else loose).append(cs)
    names = []
    for n, (p, d) in defs.items():
        refs = [r for r in d.get("references", []) if r in defs]
        own = ([] if d.get("noEngineReferences") else engine) + (nunit if "nunit.framework.dll" in d.get("precompiledReferences", []) or any("TestRunner" in r for r in d.get("references", [])) else [])
        if d.get("noEngineReferences") is not True and not d.get("overrideReferences"): pass
        if "Newtonsoft.Json.dll" in d.get("precompiledReferences", []) and d.get("noEngineReferences"): own.append(dlls["Newtonsoft.Json.dll"])
        (out / n).mkdir(exist_ok=True); (out / n / f"{n}.csproj").write_text(project(n, sources[n], own, refs)); names.append(n)
    editor = [s for s in loose if "Editor" in s.parts]; runtime = [s for s in loose if "Editor" not in s.parts]
    for n, src in (("Assembly-CSharp", runtime), ("Assembly-CSharp-Editor", editor)):
        if src: (out / n).mkdir(exist_ok=True); (out / n / f"{n}.csproj").write_text(project(n, src, engine, [x for x in defs if "Tests" not in x])); names.append(n)
    (out / "all.proj").write_text('<Project><ItemGroup>' + "".join(f'<P Include="{n}/{n}.csproj" />' for n in names) +
        '</ItemGroup><Target Name="Restore"><MSBuild Projects="@(P)" Targets="Restore" BuildInParallel="true" /></Target><Target Name="Build"><MSBuild Projects="@(P)" Targets="Build" BuildInParallel="true" StopOnFirstFailure="false" /></Target></Project>')
    subprocess.run(["dotnet", "msbuild", str(out / "all.proj"), "-t:Restore", "-v:q", "-nologo"], check=False, capture_output=True)
    r = subprocess.run(["dotnet", "msbuild", str(out / "all.proj"), "-t:Build", "-m", "-v:q", "-nologo"], capture_output=True, text=True)
    errs = sorted(set(re.sub(r" \[[^\]]*\]$", "", l.strip()) for l in (r.stdout + r.stderr).splitlines() if re.search(r"error [A-Z]+\d+", l)))
    for e in errs[:80]: print(e.replace(str(ROOT) + "/", ""))
    print(f"unity_typecheck: {len(names)} assemblies, {len(errs)} errors")
    if r.returncode or errs: return 1
    return run_tests(out, defs, sources, engine, dlls, a.only) if a.run_tests else 0

NEEDS_UNITY = ("ECall methods must be packaged", "MissingMethodException: Default constructor not found for type UnityEngine", "UnityEngine.UnityException", "The type initializer for 'UnityEngine", "SecurityException", "InternalEditorUtility", "get_dataPath_Injected", "No log scope is available",
               'Expected: not String containing "\\u0001"')  # last one: ICU ignores control characters in .NET 8, Unity\'s Mono does not

def run_tests(out, defs, sources, engine, dlls, only):
    """EditMode assemblies (includePlatforms Editor) run against the DLLs built above. Unity is absent, so engine calls throw."""
    import xml.etree.ElementTree as ET
    def closure(n, seen):
        for r in defs[n][1].get("references", []):
            if r in defs and r not in seen: seen.add(r); closure(r, seen)
        return seen
    total = dict(passed=0, failed=0, needs_unity=0, skipped=0); bad = []
    for n, (p, d) in defs.items():
        if "Tests" not in n or d.get("includePlatforms") != ["Editor"] or not sources[n] or only not in n: continue
        deps = closure(n, set()); w = out / "run" / n; w.mkdir(parents=True, exist_ok=True)
        built = [next((out / x / "bin").rglob(f"{x}.dll")) for x in deps]
        refs = "".join(f'<Reference Include="{f.stem}"><HintPath>{f}</HintPath><Private>true</Private></Reference>' for f in built + [x for x in engine])
        items = "".join(f'<Compile Include="{s}" />' for s in sources[n])
        (w / "Cwd.g.cs").write_text('[NUnit.Framework.SetUpFixture] public class ZzUnityCwd { [NUnit.Framework.OneTimeSetUp] public void Set() => System.IO.Directory.SetCurrentDirectory(@"%s"); }' % GAME)  # Unity runs tests from the project folder
        items += '<Compile Include="Cwd.g.cs" />'
        (w / "t.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><LangVersion>9.0</LangVersion><AssemblyName>{n}</AssemblyName>
<EnableDefaultItems>false</EnableDefaultItems><DefineConstants>{DEFINES}</DefineConstants><NoWarn>CS0618;CS0649;CS0414;CS1701;CS1702;MSB3277;NU1701</NoWarn></PropertyGroup><ItemGroup>{items}{refs}
<PackageReference Include="NUnit" Version="3.14.0" /><PackageReference Include="NUnit3TestAdapter" Version="4.5.0" /><PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.8.0" /></ItemGroup></Project>""")
        r = subprocess.run(["dotnet", "test", str(w / "t.csproj"), "--logger", "trx;LogFileName=r.trx", "--results-directory", str(w), "--blame-hang-timeout", "300s"], capture_output=True, text=True, cwd=GAME)
        trx = w / "r.trx"
        if not trx.exists(): bad.append(f"{n}: did not run: " + " ".join((r.stdout + r.stderr).split())[-300:]); total["failed"] += 1; continue
        ns = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"; c = dict(passed=0, failed=0, needs_unity=0, skipped=0)
        for u in ET.parse(trx).getroot().iter(ns + "UnitTestResult"):
            o = u.get("outcome")
            if o == "Passed": c["passed"] += 1
            elif o == "Failed":
                msg = "".join(u.itertext())
                if any(m in msg for m in NEEDS_UNITY): c["needs_unity"] += 1
                else: c["failed"] += 1; bad.append(f"{n}: {u.get('testName')}: {' '.join(msg.split())[:220]}")
            else: c["skipped"] += 1
        trx.unlink(); print(f"{n}: {c}")
        for k in c: total[k] += c[k]
    for b in bad[:60]: print("FAIL", b)
    print("unity_typecheck tests:", total)
    return 1 if total["failed"] else 0

if __name__ == "__main__": sys.exit(main())
