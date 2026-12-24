#!/usr/bin/env python3
"""C05: the crew matrix in code is the single source; the docs table is generated from it and a drift fails run_all.

Reads Game/Assets/Scripts/Stations/Assignment/StationMatrix.cs (the Table rows), builds the markdown table, and checks
  1. Documentation/STATION_MATRIX.md contains exactly that generated block (between the BEGIN/END markers),
  2. the table in Documentation/Decisions/DR-0013-station-matrix.md has the same Crew / Groups / Clunky Auto cells for crews 2..8.
Usage: check_station_matrix.py [--write] [--self-test]   (--write regenerates the block in STATION_MATRIX.md)
The matrix is AGENT-DERIVED and PROVISIONAL (DR-0013); this script checks consistency, not owner approval.
"""
import re, sys
from pathlib import Path

R = Path(__file__).resolve().parents[2]
CODE = R / "Game/Assets/Scripts/Stations/Assignment/StationMatrix.cs"
DOC = R / "Documentation/STATION_MATRIX.md"
DR = R / "Documentation/Decisions/DR-0013-station-matrix.md"
BEGIN, END = "<!-- BEGIN GENERATED: check_station_matrix.py -->", "<!-- END GENERATED -->"
BUS_ORDER = "DNCEORSM"  # Driver Navigator Conductor Entertainer DoorOperator(O) RoofOperator(R) Supervisor Mechanic, front to back


def parse_code(text):
    """Returns {crew: [group strings]} from the `/* n */ new[] { G(D, N), ... }` rows."""
    rows = {}
    for m in re.finditer(r"/\*\s*(\d)[^*]*\*/\s*new\[\]\s*\{(.*?)\},?\s*$", text, re.M):
        groups = ["".join(x.strip() for x in g.split(",")) for g in re.findall(r"G\(([^)]*)\)", m.group(2))]
        rows[int(m.group(1))] = groups
    return rows


def clunky(groups):
    held = set("".join(groups))
    return "".join(c for c in BUS_ORDER if c not in held)


def table(rows):
    out = ["| Crew | Groups | Clunky Auto |", "|---|---|---|"]
    for n in range(2, 9):
        g = rows[n]
        out.append("| %d | %s | %s |" % (n, ", ".join(g), ", ".join(clunky(g)) or "none"))
    return "\n".join(out)


def block(rows):
    return BEGIN + "\n" + table(rows) + "\n" + END


def doc_table_rows(text):
    d = {}
    for m in re.finditer(r"^\|\s*(\d)\s*\|([^|]*)\|([^|]*)\|\s*$", text, re.M):
        d[int(m.group(1))] = (re.sub(r"\s+", "", m.group(2)), re.sub(r"\s+", "", m.group(3)))
    return d


def problems(rows, doc_text, dr_text):
    p = []
    if sorted(rows) != list(range(1, 9)): p.append("code table must have rows 1..8, has %s" % sorted(rows))
    for n, g in rows.items():
        if n < 1 or n > 8 or len(g) != n: p.append("crew %d: %d groups (one per player expected)" % (n, len(g)))
        flat = "".join(g)
        if len(flat) != len(set(flat)) or any(c not in BUS_ORDER for c in flat): p.append("crew %d: station held twice or unknown letter" % n)
        if n > 4 and clunky(g): p.append("crew %d: Clunky Auto %s but crews of 5+ must cover everything" % (n, clunky(g)))
        for x in g:
            if len(x) > 2: p.append("crew %d: group %s holds more than 2 stations" % (n, x))
            if len(x) == 2 and abs(BUS_ORDER.index(x[0]) - BUS_ORDER.index(x[1])) != 1: p.append("crew %d: group %s is not a bus-order neighbour pair" % (n, x))
            if "D" in x and len(x) > 1 and n > 2: p.append("crew %d: driver double-hats above two players" % n)
    if not rows or sorted(rows) != list(range(1, 9)): return p
    want = block(rows)
    if want not in doc_text: p.append("Documentation/STATION_MATRIX.md is out of date with StationMatrix.cs: run `python Tools/Validation/check_station_matrix.py --write`")
    dr = doc_table_rows(dr_text)
    for n in range(2, 9):
        exp = (",".join(rows[n]), ",".join(clunky(rows[n])) or "none")
        if n not in dr: p.append("DR-0013 has no table row for crew %d" % n)
        elif dr[n][0] == "onestationeach" and all(len(x) == 1 for x in rows[n]) and dr[n][1] == exp[1]: pass   # DR-0013 words crew 8 as "one station each"
        elif dr[n] != exp: p.append("DR-0013 row for crew %d is %s but code says %s" % (n, dr[n], exp))
    return p


def self_test():
    code = "/* 2 */ new[] { G(D, N), G(O, R) },\n/* 3 */ new[] { G(D), G(O, R), G(S, M) },\n"
    rows = parse_code(code)
    assert rows == {2: ["DN", "OR"], 3: ["D", "OR", "SM"]}, rows
    assert clunky(rows[2]) == "CESM" and clunky(rows[3]) == "NCE"
    assert table({n: rows.get(n, ["D"]) for n in range(2, 9)}).count("\n") == 8
    full = {n: [c for c in BUS_ORDER[:n - 1]] + [BUS_ORDER[n - 1:]] for n in range(1, 9)}
    full[8] = list(BUS_ORDER)
    bad = dict(full); bad[5] = ["D", "N", "C", "E", "OSM"]
    assert any("more than 2" in x for x in problems(bad, "", ""))
    assert any("out of date" in x for x in problems(full, "nothing", ""))
    real = parse_code(CODE.read_text(encoding="utf-8"))
    assert sorted(real) == list(range(1, 9)), "could not parse the real table"
    assert not [x for x in problems(real, block(real), "\n".join("| %d | %s | %s |" % (n, ", ".join(real[n]), ", ".join(clunky(real[n])) or "none") for n in range(2, 9)))], "self-consistency"
    print("check_station_matrix self-test ok")


def main(argv):
    if "--self-test" in argv: self_test(); return 0
    rows = parse_code(CODE.read_text(encoding="utf-8"))
    doc = DOC.read_text(encoding="utf-8") if DOC.exists() else ""
    if "--write" in argv:
        b = block(rows)
        if BEGIN in doc and END in doc: doc = re.sub(re.escape(BEGIN) + ".*?" + re.escape(END), lambda m: b, doc, flags=re.S)
        else: doc = "# Station matrix (generated)\n\nAGENT-DERIVED, PROVISIONAL, awaiting owner approval (DR-0013). Generated from StationMatrix.cs by Tools/Validation/check_station_matrix.py: do not edit the block by hand.\nLetters: D Driver, N Navigator, C Conductor, E Entertainer, O DoorOperator, R RoofOperator, S Supervisor, M Mechanic. One group per player; a station in no group runs on Clunky Auto.\n\n" + b + "\n"
        DOC.write_text(doc, encoding="utf-8", newline="\n"); print("wrote", DOC); return 0
    p = problems(rows, doc, DR.read_text(encoding="utf-8"))
    for x in p: print("FAIL:", x)
    if not p: print("station matrix: code, STATION_MATRIX.md and DR-0013 agree (crews 1..8; agent-derived, awaiting owner approval)")
    return 1 if p else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
