#!/usr/bin/env python3
"""
Eight real player processes on this machine: one host and seven clients over loopback UDP, one player per station.

This checks the built game as separate programs. It is NOT a test between computers: no real network, latency or NAT.
Usage: python Tools/Validation/net_smoke.py [--loss 0.05] [--players 8]
"""
import argparse
import json
import pathlib
import subprocess
import sys
import tempfile
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
EXE = ROOT / "Game" / "Build" / "TerribleTransit.exe"
CLIENT_STATIONS = ["Driver", "DoorOperator", "Conductor", "Mechanic", "Entertainer", "Navigator", "RoofOperator"]
HOST_STATION = "Supervisor"
STATION_INDEX = {n: i for i, n in enumerate(["Driver", "Navigator", "Conductor", "DoorOperator", "Mechanic", "RoofOperator", "Entertainer", "Supervisor"])}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--players", type=int, default=8)
    ap.add_argument("--loss", type=float, default=0.0)
    ap.add_argument("--seconds", type=int, default=25)
    ap.add_argument("--port", type=int, default=47790)
    ap.add_argument("--delay", type=int, default=0, help="added one-way delay per process, ms")
    ap.add_argument("--jitter", type=int, default=0, help="added random extra delay, ms")
    args = ap.parse_args()
    if not EXE.exists():
        print("no player build:", EXE)
        return 2
    out = pathlib.Path(tempfile.mkdtemp(prefix="tt_net_"))
    names = ["Host"] + [f"P{i}" for i in range(2, args.players + 1)]
    procs = []
    for i, name in enumerate(names):
        command = [str(EXE), "-batchmode", "-nographics", "-logFile", str(out / f"{name}.log"),
                   "-ttPort", str(args.port), "-ttName", name, "-ttLoss", str(args.loss), "-ttDelay", str(args.delay), "-ttJitter", str(args.jitter), "-ttReport", str(out / f"{name}.json")]
        if i == 0:
            command += ["-ttNet", "host", "-ttPlayers", str(args.players), "-ttTake", HOST_STATION, "-ttSeconds", str(args.seconds + 6)]
        else:
            command += ["-ttNet", "join", "-ttTake", CLIENT_STATIONS[i - 1], "-ttSeconds", str(args.seconds)]
        procs.append(subprocess.Popen(command))
        time.sleep(1.5 if i == 0 else 0.2)

    deadline = time.time() + args.seconds + 120
    for p in procs:
        try:
            p.wait(timeout=max(1, deadline - time.time()))
        except subprocess.TimeoutExpired:
            p.kill()

    failures = []
    reports = {}
    for name in names:
        path = out / f"{name}.json"
        if path.exists():
            reports[name] = json.loads(path.read_text(encoding="utf-8"))
        else:
            failures.append(f"{name}: no report")
        log = out / f"{name}.log"
        text = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
        for line in text.splitlines():
            if "Exception" in line:
                failures.append(f"{name}: {line.strip()[:200]}")
                break

    def check(ok, message):
        if not ok:
            failures.append(message)

    host = reports.get("Host")
    if host:
        check(host["station"] == HOST_STATION, f"host mans {host['station']}")
        check(host["commands"] >= args.players - 1, f"host accepted only {host['commands']} commands")
        check(host["players"] == 1, f"host still counts {host['players']} players after the clients left")
        left = [i for i, op in enumerate(host["operators"]) if op and i != STATION_INDEX[HOST_STATION]]
        check(not left, f"stations {left} still held after the clients left")
    clients = [reports[n] for n in names[1:] if n in reports]
    for i, name in enumerate(names[1:]):
        r = reports.get(name)
        if not r:
            continue
        want = CLIENT_STATIONS[i]
        check(r["inShift"] >= args.seconds - 0.5, f"{name}: in the shift only {r['inShift']} s")
        check(r["station"] == want, f"{name}: wanted {want}, has {r['station']}")
        check(r["states"] > args.seconds * 8, f"{name}: only {r['states']} state messages")
        check(r["passengerStates"] > args.seconds * 4, f"{name}: only {r['passengerStates']} passenger messages")
        check(r["passengers"] > 0, f"{name}: sees no passengers")
        # once the entertainer has left, the host puts the radio back on, so only clients who still see one can be asked
        if "Entertainer" in CLIENT_STATIONS[: args.players - 1] and r["operators"][STATION_INDEX["Entertainer"]]:
            check(r["music"] == "Karaoke", f"{name}: music is {r['music']}, the entertainer's change did not arrive")
    if "Entertainer" in CLIENT_STATIONS[: args.players - 1]:
        heard = sum(c["music"] == "Karaoke" for c in clients)
        check(heard * 2 >= len(clients), f"only {heard} of {len(clients)} clients saw the entertainer's change")
    if clients and "Driver" in CLIENT_STATIONS[: args.players - 1]:
        distances = [c["busDistance"] for c in clients]
        check(min(distances) > 20, f"the client at the wheel did not move the bus: {distances}")
        check(max(distances) - min(distances) < 5, f"clients disagree where the bus is: {distances}")

    print(f"players {args.players}, simulated loss {args.loss:.0%}, delay {args.delay} ms, jitter {args.jitter} ms, logs {out}")
    waits = sorted(c["responseMs"] for c in clients if c.get("responseMs", -1) >= 0)
    if waits:
        print(f"  clients saw their own body move after {waits[0]} to {waits[-1]} ms (median {waits[len(waits) // 2]})")
    for name in names:
        if name in reports:
            r = reports[name]
            print(f"  {name:5} station={r['station']:13} bus={r['busDistance']:7} m  states={r['states']:5} passengers={r['passengers']:3} music={r['music']}")
    for f in failures:
        print("FAIL", f)
    print("RESULT:", "PASS" if not failures else f"FAIL ({len(failures)})")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
