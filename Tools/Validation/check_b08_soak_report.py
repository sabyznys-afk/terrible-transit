#!/usr/bin/env python3
"""B08: read the one-line summary that PhysicsSoak60Tests writes into Reports/b08_physics_soak.md and re-check it.

Limits (B01 gate / DR-0002): step p95 <= 4 ms, jitter <= 2 cm. PROVISIONAL limits are my own numbers, mirrored from the test.
Exit 0 = report present, PASS, and all numbers inside the limits. Exit 1 = FAIL or inconsistent. Exit 2 = no report yet
(Unity has not run the soak: this is NOT a pass; run_all should treat it as 'needs a human/Unity runner').
Usage: check_b08_soak_report.py [report.md]   |   --self-test
"""
import re, sys
from pathlib import Path

TAG = "B08_SOAK_SUMMARY"
LIMITS = {"p95_ms": 4.0, "jitter_cm": 2.0, "settled_ke_j_per_kg": 0.05, "sleeping_ke_j_per_kg": 0.00005}  # last two PROVISIONAL


def parse(text):
    for line in text.splitlines():
        if line.startswith(TAG + " "):
            return dict(kv.split("=", 1) for kv in line[len(TAG) + 1:].split() if "=" in kv)
    return None


def check(kv):
    errs = []
    if kv.get("result") != "PASS":
        errs.append("result=%s" % kv.get("result"))
    try:
        f = lambda k: float(kv[k])
        for k, lim in LIMITS.items():
            if f(k) > lim:
                errs.append("%s %s > %s" % (k, f(k), lim))
        if f("sim_s") < 1800: errs.append("only %s s simulated (<1800)" % kv["sim_s"])
        if int(kv["bodies"]) != 60: errs.append("bodies != 60")
        if int(kv["max_roots"]) != 60: errs.append("max_roots != 60")
        for k in ("escaped", "non_finite", "budget_violations"):
            if int(kv[k]) != 0: errs.append("%s=%s" % (k, kv[k]))
    except (KeyError, ValueError) as e:
        errs.append("missing or bad field %s" % e)
    return errs


def self_test():
    good = ("%s result=PASS bodies=60 sim_s=1800.0 steps=108000 cycles=57 wall_s=90.0 p95_ms=0.300 jitter_cm=0.50 "
            "settled_ke_j_per_kg=0.0001 sleeping_ke_j_per_kg=0.0 escaped=0 non_finite=0 max_roots=60 budget_violations=0" % TAG)
    assert check(parse(good)) == []
    for bad in (good.replace("PASS", "FAIL"), good.replace("p95_ms=0.300", "p95_ms=4.5"), good.replace("escaped=0", "escaped=2"),
                good.replace("sim_s=1800.0", "sim_s=64.0"), good.replace("jitter_cm=0.50", "jitter_cm=2.5"), good.replace("max_roots=60", "max_roots=61")):
        assert check(parse(bad)), bad
    assert parse("nothing here") is None
    print("check_b08_soak_report self-test OK")
    return 0


def main(argv):
    if argv[:1] == ["--self-test"]:
        return self_test()
    p = Path(argv[0] if argv else Path(__file__).resolve().parents[2] / "Reports" / "b08_physics_soak.md")
    if not p.exists():
        print("B08: %s missing: the soak has not been run in Unity (not a pass)" % p); return 2
    kv = parse(p.read_text(encoding="utf-8"))
    if kv is None:
        print("B08: no %s line in %s" % (TAG, p)); return 1
    errs = check(kv)
    print("B08 soak: %s" % ("OK" if not errs else "; ".join(errs)))
    return 1 if errs else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
