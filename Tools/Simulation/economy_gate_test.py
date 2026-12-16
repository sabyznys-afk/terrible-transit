#!/usr/bin/env python3
"""Tests the E01 --gate logic of economy_sim.py (not the balance): a band that contains the median passes,
a band that excludes it fails, and the CLI exit code follows. Stdlib only."""
import pathlib, subprocess, sys
HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import economy_sim as e

def main():
    saved = dict(e.TARGET_HOURS)
    try:
        e.TARGET_HOURS.clear(); e.TARGET_HOURS.update({"S1": (0.0, 1000.0)})
        ok, L = e.gate(1, 60, "k_of_5"); assert ok and L[-1].startswith("PASS"), L
        e.TARGET_HOURS.clear(); e.TARGET_HOURS.update({"S1": (0.0, 0.01)})
        ok, L = e.gate(1, 60, "k_of_5"); assert not ok and "| S1 |" in "\n".join(L) and L[-1].startswith("FAIL"), L
    finally:
        e.TARGET_HOURS.clear(); e.TARGET_HOURS.update(saved)
    p = subprocess.run([sys.executable, str(HERE / "economy_sim.py"), "--gate", "--crews", "60"], capture_output=True, text=True)
    last = p.stdout.strip().splitlines()[-1]
    assert (p.returncode == 0) == last.startswith("PASS"), (p.returncode, last)
    assert "| Stage | median h |" in p.stdout, p.stdout
    print("PASS  economy gate self-test (band in/out, exit code matches verdict)")

if __name__ == "__main__":
    main()
