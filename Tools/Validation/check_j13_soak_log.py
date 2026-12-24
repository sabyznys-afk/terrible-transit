#!/usr/bin/env python3
"""J13: analyse a long-session soak log (CSV) and check the memory growth limit. Stdlib only.

CSV header (names case-insensitive, extra columns ignored):
  timestamp,working_set_bytes,handles,gc_heap_bytes
  timestamp = ISO-8601 (2026-01-01T10:00:00Z) or seconds (a number). gc_heap_bytes may be empty or absent: then the GC heap is
  reported 'not measured' (the player has no GC logger today, see Documentation/J13_SOAK_RUNBOOK.md) and is not checked.
Method: drop the first --warmup-min minutes (default 30), least-squares line through the rest, growth per hour = slope*3600 / fitted
value at the start of the kept window, as a percent. Limit: 5 percent per hour (board J13) for working set and GC heap; handles are
reported and held to the same limit. Also needs --min-hours of data (default 8, the board's soak length) and >= 10 kept samples.
Exit 0 = PASS, 1 = FAIL, 2 = NOT RUN (no log; this is not a pass).
Usage: check_j13_soak_log.py [log.csv] [--warmup-min N] [--limit-pct P] [--min-hours H]   |   --self-test
"""
import argparse, csv, datetime, math, pathlib, sys, tempfile, os

def ts(v):
    v = v.strip()
    try: return float(v)
    except ValueError: pass
    return datetime.datetime.fromisoformat(v.replace("Z", "+00:00")).timestamp()

def load(path):
    with open(path, encoding="utf-8-sig", newline="") as f:
        rd = csv.DictReader(f); rd.fieldnames = [h.strip().lower() for h in rd.fieldnames or []]
        need = ("timestamp", "working_set_bytes", "handles")
        for n in need:
            if n not in rd.fieldnames: raise ValueError("missing column " + n)
        rows = []
        for r in rd:
            if not (r.get("timestamp") or "").strip(): continue
            g = (r.get("gc_heap_bytes") or "").strip()
            rows.append((ts(r["timestamp"]), float(r["working_set_bytes"]), float(r["handles"]), float(g) if g else None))
    rows.sort(key=lambda x: x[0]); return rows

def fit(xs, ys):
    n = len(xs); mx = sum(xs) / n; my = sum(ys) / n
    sxx = sum((x - mx) ** 2 for x in xs)
    if sxx == 0: raise ValueError("all samples share one timestamp")
    b = sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / sxx
    return b, my - b * mx   # slope per second, intercept

def analyse(rows, warmup_min=30.0, limit=5.0, min_hours=8.0):
    errs, out = [], {}
    if len(rows) < 2: return ["fewer than 2 samples"], out
    t0 = rows[0][0]; hours = (rows[-1][0] - t0) / 3600.0; out["hours"] = hours; out["samples"] = len(rows)
    if hours < min_hours: errs.append("log covers %.2f h, need >= %.1f h" % (hours, min_hours))
    kept = [r for r in rows if r[0] - t0 >= warmup_min * 60]; out["kept"] = len(kept)
    if len(kept) < 10: errs.append("only %d samples after warmup (need 10)" % len(kept)); return errs, out
    for name, idx in (("working_set", 1), ("handles", 2), ("gc_heap", 3)):
        pts = [(r[0] - t0, r[idx]) for r in kept if r[idx] is not None]
        if len(pts) < 10: out[name] = None; continue
        b, a = fit([p[0] for p in pts], [p[1] for p in pts]); start = a + b * pts[0][0]
        if start <= 0: errs.append("%s: fitted start value <= 0" % name); continue
        pct = b * 3600.0 / start * 100.0; out[name] = pct
        if pct > limit: errs.append("%s grows %.2f %%/h > %.1f %%/h" % (name, pct, limit))
    return errs, out

def main(argv):
    ap = argparse.ArgumentParser(); ap.add_argument("log", nargs="?"); ap.add_argument("--warmup-min", type=float, default=30.0)
    ap.add_argument("--limit-pct", type=float, default=5.0); ap.add_argument("--min-hours", type=float, default=8.0); ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args(argv)
    if a.self_test: return self_test()
    p = pathlib.Path(a.log) if a.log else pathlib.Path(__file__).resolve().parents[2] / "Reports/j13_soak_log.csv"
    if not p.exists(): print("J13 NOT RUN: %s missing: no soak was run (not a pass)" % p); return 2
    try: rows = load(p)
    except Exception as e: print("J13 FAIL: cannot read log: %s" % e); return 1
    errs, out = analyse(rows, a.warmup_min, a.limit_pct, a.min_hours)
    for k in ("working_set", "handles", "gc_heap"):
        if k in out: print("  %-12s %s" % (k, "not measured" if out[k] is None else "%+.2f %%/h" % out[k]))
    for e in errs: print("  FAIL: " + e)
    print("J13 %s (%d samples, %.2f h, warmup %g min dropped; MEASURED from the log; crashes and desync > 2 s are NOT checked here)" % ("FAIL" if errs else "PASS", out.get("samples", 0), out.get("hours", 0.0), a.warmup_min))
    return 1 if errs else 0

def synth(hours, ws_slope_pct, handle_slope_pct, gc=True, step=60, warm_bump=True):
    rows = []
    for i in range(int(hours * 3600 / step) + 1):
        t = i * step; h = t / 3600.0
        ws = 1.0e9 * (1 + ws_slope_pct / 100 * h) + (3e8 * math.exp(-t / 600.0) if warm_bump else 0) + 2e6 * math.sin(i)
        hd = 800 * (1 + handle_slope_pct / 100 * h) + (i % 5)
        rows.append((1.7e9 + t, ws, hd, ws * 0.4 if gc else None))
    return rows

def self_test():
    ok = True
    def chk(n, c):
        nonlocal ok; print(("ok   " if c else "FAIL ") + n); ok = ok and c
    e, o = analyse(synth(8.5, 0.0, 0.0)); chk("flat log passes (warmup bump dropped)", e == [] and abs(o["working_set"]) < 0.5)
    e, o = analyse(synth(8.5, 12.0, 0.0)); chk("leaky working set fails", any("working_set" in x for x in e) and 10 < o["working_set"] < 14)
    e, o = analyse(synth(8.5, 0.0, 20.0)); chk("leaking handles fail", any("handles" in x for x in e))
    e, o = analyse(synth(8.5, 4.0, 4.0)); chk("4 %/h is inside the limit", e == [])
    e, o = analyse(synth(2.0, 0.0, 0.0)); chk("a 2 h log is too short", any("need >=" in x for x in e))
    e, o = analyse(synth(8.5, 0.0, 0.0, gc=False)); chk("missing GC column is 'not measured', not a failure", e == [] and o["gc_heap"] is None)
    e, o = analyse(synth(8.5, 0.0, 0.0)[:12]); chk("too few samples fails", e != [])
    d = tempfile.mkdtemp(); p = os.path.join(d, "s.csv")
    with open(p, "w", newline="") as f:
        w = csv.writer(f); w.writerow(["timestamp", "working_set_bytes", "handles", "gc_heap_bytes"])
        for r in synth(8.5, 0.0, 0.0): w.writerow([datetime.datetime.fromtimestamp(r[0], datetime.timezone.utc).isoformat(), r[1], r[2], r[3]])
    chk("CSV with ISO timestamps: exit 0", main([p]) == 0)
    with open(p, "w", newline="") as f:
        w = csv.writer(f); w.writerow(["timestamp", "working_set_bytes", "handles", "gc_heap_bytes"])
        for r in synth(8.5, 15.0, 0.0): w.writerow([r[0], r[1], r[2], r[3]])
    chk("leaky CSV with numeric timestamps: exit 1", main([p]) == 1)
    chk("no log: exit 2", main([os.path.join(d, "none.csv")]) == 2)
    print("SELF-TEST " + ("PASS" if ok else "FAIL")); return 0 if ok else 1

if __name__ == "__main__": sys.exit(main(sys.argv[1:]))
