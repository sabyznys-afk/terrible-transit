#!/usr/bin/env python3
"""
Analyse a REAL bandwidth capture for S-05 / F-028. Input CSV from the net debug overlay ("Copy diagnostics", F-025) with header:
  t_sec,client_id,bytes_in,bytes_out        (one row per client per second; bytes include transport overhead as reported by ITransportAdapter stats)
Output: per-client and overall p50/p95/p99/max downstream KB/s, pass/fail vs 40 KB/s p95, host upstream if client_id == host.
Exit code 0 = pass, 1 = fail, 2 = bad input.  Usage: analyze_capture.py capture.csv [--host-id H] [--limit 40]
"""
import csv, sys, argparse, collections
def pct(xs, p): s = sorted(xs); return s[min(len(s) - 1, int(p / 100.0 * len(s)))]
def main():
    ap = argparse.ArgumentParser(); ap.add_argument("csv"); ap.add_argument("--host-id"); ap.add_argument("--limit", type=float, default=40.0); a = ap.parse_args()
    down = collections.defaultdict(list); up = collections.defaultdict(list)
    try:
        for row in csv.DictReader(open(a.csv)):
            down[row["client_id"]].append(float(row["bytes_in"]) / 1000.0); up[row["client_id"]].append(float(row["bytes_out"]) / 1000.0)
    except (KeyError, ValueError, OSError) as e:
        print("bad input:", e); return 2
    if not down: print("no rows"); return 2
    ok = True
    print("client,seconds,p50,p95,p99,max (KB/s downstream)")
    for c, xs in sorted(down.items()):
        if c == a.host_id: continue
        p95 = pct(xs, 95); ok &= p95 <= a.limit
        print(f"{c},{len(xs)},{pct(xs,50):.1f},{p95:.1f},{pct(xs,99):.1f},{max(xs):.1f}")
    if a.host_id and a.host_id in up: print(f"host upstream p95 {pct(up[a.host_id],95):.1f} KB/s")
    print("RESULT:", "PASS" if ok else "FAIL", f"(limit {a.limit} KB/s p95; minimum 600 s per client for a valid S-05 capture)")
    short = [c for c, xs in down.items() if len(xs) < 600 and c != a.host_id]
    if short: print("WARNING: captures shorter than 600 s:", ", ".join(short))
    return 0 if ok else 1
if __name__ == "__main__": sys.exit(main())
