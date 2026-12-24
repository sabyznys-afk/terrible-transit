#!/usr/bin/env python3
"""J07/J08: release-candidate dependency report. Stdlib only, read-only, runs no Unity.

For each J08 dependency prints: status, evidence, what is missing. A dependency is MET only when the registry says
'done' AND its required artifact exists (and, where we can check it, shows a pass). Nothing is inferred; a missing artifact
is reported as missing. Also reads Documentation/REGRESSION_MATRIX.md: a PASS cell must name an existing artifact file.

Sources: AI/Registry/state.json, Documentation/V3_EXECUTION_BOARD.md, Reports/, Documentation/.
Usage: rc_report.py [--root PATH] [--json] [--self-test]
Exit 0 = every dependency MET (go is still a human decision), 1 = at least one not met.
"""
import argparse, glob, json, pathlib, re, subprocess, sys, tempfile, shutil

DEPS = ["F08", "G13", "I07", "J07", "J07b", "J10", "J11", "J12", "J13", "J14", "J15", "O08"]
# Required artifacts per dependency: (description, [glob patterns relative to root]). Written by this report's author from the board's
# 'Evidence' column; if the real artifact is named differently the dependency stays unmet until the owner of the task renames or amends this table.
ART = {
 "F08": ("native reviewer reports (human, H-7)", ["Reports/f08_*", "Documentation/F08_*"]),
 "G13": ("licence log + passing lint, plus human finishing pass record", ["Documentation/ASSET_LICENCE_LOG.json", "Reports/g13_finishing_pass*"]),
 "I07": ("rc branch upload and Steam review submission record (human)", ["Reports/i07_*"]),
 "J07": ("regression matrix with every cell PASS", ["Documentation/REGRESSION_MATRIX.md"]),
 "J07b": ("freeze-build regression matrix with every cell PASS", ["Documentation/REGRESSION_MATRIX.md"]),
 "J10": ("independent security review report", ["Reports/j10_*", "Documentation/J10_*"]),
 "J11": ("content validator clean in CI", ["Tools/Validation/validate_content.py"]),
 "J12": ("clean-machine run report (j12_clean_machine.json, PASS)", ["Reports/j12_clean_machine.json", "Reports/j12_out/j12_clean_machine.json"]),
 "J13": ("8 h soak log that passes check_j13_soak_log.py", ["Reports/j13_soak_log.csv"]),
 "J14": ("multiplayer scenario suite results at 2/4/8 players", ["Reports/j14_*"]),
 "J15": ("accessibility verification, 100 percent pass or waiver", ["Documentation/ACCESSIBILITY_VERIFICATION.md"]),
 "O08": ("playtest session 6 report (human)", ["Reports/o08_*"]),
}
CELL = re.compile(r"^(NOT RUN|PASS|FAIL)(?:\s+(\S+))?$")

def board_rows(root):
    p = root / "Documentation/V3_EXECUTION_BOARD.md"; out = {}
    if not p.exists(): return out
    for ln in p.read_text(encoding="utf-8").splitlines():
        c = [x.strip() for x in ln.strip().strip("|").split("|")]
        if ln.startswith("| ") and len(c) >= 10 and re.fullmatch(r"[A-Z]\d+b?", c[0]):
            out[c[0]] = {"title": c[1], "deps": c[5], "type": c[6], "acceptance": c[7], "evidence_needed": c[8]}
    return out

def matrix(root):
    """returns (counts, problems) over every data cell of the two grids"""
    p = root / "Documentation/REGRESSION_MATRIX.md"; cnt = {"PASS": 0, "FAIL": 0, "NOT RUN": 0, "INVALID": 0}; probs = []
    if not p.exists(): return None, ["Documentation/REGRESSION_MATRIX.md missing"]
    for ln in p.read_text(encoding="utf-8").splitlines():
        if not ln.startswith("|") or ln.startswith("|---"): continue
        c = [x.strip() for x in ln.strip().strip("|").split("|")]
        for cell in c[1:]:
            m = CELL.match(cell.replace("`", ""))
            if not m: continue
            st, art = m.groups()
            if st == "NOT RUN": cnt["NOT RUN"] += 1
            elif art and (root / art).is_file(): cnt[st] += 1
            else: cnt["INVALID"] += 1; probs.append("cell '%s' names no existing artifact" % cell)
    return cnt, probs

def j13_state(root):
    p = root / "Reports/j13_soak_log.csv"
    if not p.exists(): return None
    r = subprocess.run([sys.executable, str(root / "Tools/Validation/check_j13_soak_log.py"), str(p)], capture_output=True, text=True)
    return r.returncode, (r.stdout.strip().splitlines() or [""])[-1]

def g13_state(root):
    p = root / "Tools/Validation/check_asset_licence_log.py"
    if not p.exists(): return None
    r = subprocess.run([sys.executable, str(p), "--root", str(root)], capture_output=True, text=True)
    return r.returncode, (r.stdout.strip().splitlines() or [""])[-1]

def report(root):
    st = json.load(open(root / "AI/Registry/state.json", encoding="utf-8")); bd = board_rows(root); cnt, mprobs = matrix(root); rows = []
    for d in DEPS:
        s = st.get(d, {}); status = s.get("status", "ABSENT"); desc, pats = ART[d]
        found = sorted({pathlib.Path(f).relative_to(root).as_posix() for pat in pats for f in glob.glob(str(root / pat))})
        missing = []; notes = []
        if status != "done": missing.append("registry status is '%s', not 'done'" % status)
        if d in ("J07", "J07b"):
            if cnt is None: missing.append("regression matrix file missing")
            else:
                notes.append("matrix cells: %d PASS, %d FAIL, %d NOT RUN, %d INVALID" % (cnt["PASS"], cnt["FAIL"], cnt["NOT RUN"], cnt["INVALID"]))
                if cnt["PASS"] == 0 or cnt["FAIL"] or cnt["NOT RUN"] or cnt["INVALID"]: missing.append("matrix is not all PASS with artifacts")
        elif not found: missing.append("artifact not found: " + desc)
        if d == "J13":
            j = j13_state(root)
            if j is None: missing.append("no soak log (exit 2 'not run')")
            else:
                notes.append("check_j13_soak_log: " + j[1])
                if j[0] != 0: missing.append("soak log does not pass")
        if d == "G13":
            g = g13_state(root)
            if g is not None: notes.append("licence lint: " + g[1] + " (coverage lint only, not legal review)")
            if not found or not any(f.startswith("Reports/g13_finishing_pass") for f in found): missing.append("no record of the human finishing pass")
        if bd.get(d, {}).get("type") == "human" and not [f for f in found if f.startswith(("Reports/", "Documentation/"))]: missing.append("human task: needs a person; none is claimed here")
        met = not missing
        rows.append({"id": d, "title": bd.get(d, {}).get("title", "(not on the board)"), "type": bd.get(d, {}).get("type", "?"), "status": status,
                     "evidence": (s.get("evidence") or "none recorded")[:400], "artifacts_found": found, "notes": notes, "missing": missing, "met": met})
    return rows, cnt, mprobs

def main(argv):
    ap = argparse.ArgumentParser(); ap.add_argument("--root", default=str(pathlib.Path(__file__).resolve().parents[2])); ap.add_argument("--json", action="store_true"); ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args(argv)
    if a.self_test: return self_test()
    root = pathlib.Path(a.root); rows, cnt, mprobs = report(root)
    if a.json: print(json.dumps({"deps": rows, "matrix": cnt}, indent=1))
    else:
        print("J08 release-candidate dependency report (read-only; MEASURED = read from files, nothing is run in Unity)")
        for r in rows:
            print("\n%-5s %-7s registry=%s  %s [%s]" % (r["id"], "MET" if r["met"] else "NOT MET", r["status"], r["title"][:70], r["type"]))
            print("   evidence: " + r["evidence"])
            for n in r["notes"]: print("   note: " + n)
            print("   artifacts: " + (", ".join(r["artifacts_found"]) or "none"))
            for m in r["missing"]: print("   missing: " + m)
        for p in mprobs: print("matrix problem: " + p)
    unmet = [r["id"] for r in rows if not r["met"]]
    print("\nSUMMARY: %d of %d dependencies met; not met: %s" % (len(rows) - len(unmet), len(rows), ", ".join(unmet) or "none"))
    print("RC verdict: %s (go/no-go stays a human decision)" % ("all dependencies met" if not unmet else "NO-GO"))
    return 1 if unmet else 0

def self_test():
    d = pathlib.Path(tempfile.mkdtemp()); ok = True
    def chk(n, c):
        nonlocal ok; print(("ok   " if c else "FAIL ") + n); ok = ok and c
    try:
        (d / "AI/Registry").mkdir(parents=True); (d / "Documentation").mkdir(); (d / "Reports").mkdir()
        (d / "AI/Registry/state.json").write_text(json.dumps({k: {"status": "todo", "evidence": "x"} for k in DEPS}))
        m = d / "Documentation/REGRESSION_MATRIX.md"
        m.write_text("| Players | Shift |\n|---|---|\n| 2 | NOT RUN |\n| 3 | PASS Reports/none.md |\n")
        c, p = matrix(d); chk("PASS without artifact is INVALID", c["INVALID"] == 1 and c["PASS"] == 0 and c["NOT RUN"] == 1)
        (d / "Reports/real.md").write_text("x"); m.write_text("| 2 | PASS Reports/real.md |\n"); c, p = matrix(d); chk("PASS with artifact counts", c["PASS"] == 1 and not p)
        rows, _, _ = report(d); chk("all unmet on empty tree", not any(r["met"] for r in rows))
        s = json.loads((d / "AI/Registry/state.json").read_text()); s["F08"]["status"] = "done"; (d / "AI/Registry/state.json").write_text(json.dumps(s))
        rows, _, _ = report(d); chk("done without artifact stays unmet", not [r for r in rows if r["id"] == "F08"][0]["met"])
        chk("exit code 1 when unmet", main(["--root", str(d)]) == 1)
    finally: shutil.rmtree(d, ignore_errors=True)
    print("SELF-TEST " + ("PASS" if ok else "FAIL")); return 0 if ok else 1

if __name__ == "__main__": sys.exit(main(sys.argv[1:]))
