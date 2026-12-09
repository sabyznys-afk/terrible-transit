#!/usr/bin/env python3
"""
Terrible Transit Co. bandwidth simulator v2 (A10 input, S-05 preparation).  Deterministic.  MODEL, NOT MEASUREMENT.

V2 v1 was a static sum x 1.30 fudge.  It could not show p95 compliance.  This version:
  * builds per-tick packets: payload bytes -> fragments by MTU -> explicit IP/UDP + transport + NetEnvelope(12 B, spec'd) overhead
  * models retransmission of RELIABLE traffic as 1/(1-loss) plus ACK cost; unreliable snapshots are not retransmitted
  * samples a 1-second-window time series with chaos bursts (many awake objects + event spikes) and reports p50/p95/p99/max
  * reports host upstream for 7 clients, late-join snapshot burst (<=250 KB, F-020) and reconnect storms
  * evaluates acceleration levers (quantisation, delta skip, rate tiers, passenger tiering) singly and combined
ASSUMED = tuning input until the S-05 capture replaces it (use analyze_capture.py on real per-second counters from the net overlay).
Pass criterion (F-028): per-client DOWNSTREAM p95 <= 40 KB/s at 8 players, worst-case scenario.
Not modelled: Steam Voice (separate path; measure in A11), platform/Steam relay headers beyond the assumed constant.
"""
import argparse, json, math, random

IP_UDP = 28                 # IPv4 + UDP header (fixed)
TRANSPORT_HDR = 24          # ASSUMED per-packet transport header (SteamNetworkingSockets / UTP differ; measure in S-01)
ENVELOPE = 12               # NetEnvelope.HeaderSize (spec'd in contracts)
MTU_PAYLOAD = 1200          # TransportConfig.MaxPacketBytes
TICK_HZ = 30
KB = 1000.0

LEVERS = {
    "L1_quantise":  "object/root state 18 B -> 12 B (16-bit quantised pos/rot)",
    "L2_delta":     "skip unchanged awake objects: 35 percent of object updates suppressed",
    "L3_rate_tier": "far objects (half of awake) at 10 Hz instead of 20 Hz",
    "L4_pax_tier":  "28 seated/kinematic passengers at 5 Hz instead of 10 Hz",
}

def window_bytes(rng, players, awake, events_kbs, loss, levers, passengers=40, active_roots=12, aggregate=True):
    obj_b = 12 if "L1_quantise" in levers else 18
    skip = 0.65 if "L2_delta" in levers else 1.0
    # unreliable payload per second
    bus = 28 * TICK_HZ
    plr = (players - 1) * 20 * TICK_HZ
    far = awake * 0.5
    obj_hz = lambda n_near, n_far: n_near * 20 + (n_far * 10 if "L3_rate_tier" in levers else n_far * 20)
    objects = obj_hz(awake - far, far) * obj_b * skip
    if "L4_pax_tier" in levers: pax = (12 * 10 + 28 * 5) * 10
    else: pax = passengers * 10 * 10
    roots = active_roots * 20 * obj_b
    unrel = bus + plr + objects + pax + roots
    # messages per tick (each carries an envelope): bus, players, objects, roots, passengers(1/3 tick)
    msgs_per_s = TICK_HZ * (1 + 1 + (1 if awake > 0 else 0) + 1) + 10
    # packetisation: one aggregate datagram per tick per client, fragmented at MTU
    per_tick_payload = unrel / TICK_HZ + msgs_per_s / TICK_HZ * ENVELOPE
    frags = max(1, math.ceil(per_tick_payload / MTU_PAYLOAD))
    pkts = TICK_HZ * frags if aggregate else TICK_HZ * 5 * frags      # no aggregation: one datagram per message kind per tick
    overhead = pkts * (IP_UDP + TRANSPORT_HDR)
    rel_payload = events_kbs * KB
    rel_with_retx = rel_payload / max(0.01, (1 - loss))
    rel_overhead = (rel_with_retx / 400.0) * (IP_UDP + TRANSPORT_HDR + ENVELOPE)      # ~400 B average reliable packet
    total = unrel + msgs_per_s * ENVELOPE + overhead + rel_with_retx + rel_overhead
    return total / KB

def series(seed, players, loss, levers, seconds=4 * 3600, burst_p=0.012, worst_awake=40, typ_awake=12):
    """1 s windows. Bursts: p per second to enter a chaos burst of 4-8 s with awake=worst and events 4 KB/s."""
    rng = random.Random(f"{seed}-{players}-{loss}-{sorted(levers)}"); out = []; burst = 0
    for _ in range(seconds):
        if burst == 0 and rng.random() < burst_p: burst = rng.randint(4, 8)
        if burst > 0:
            awake = min(worst_awake, max(25, round(rng.gauss(worst_awake - 3, 3)))); ev = rng.uniform(3.0, 4.5); burst -= 1
        else:
            awake = max(0, min(worst_awake, round(rng.gauss(typ_awake, 5)))); ev = max(0.3, rng.gauss(1.2, 0.6))
        out.append(window_bytes(rng, players, awake, ev, loss, levers))
    return out

def pct(xs, p): s = sorted(xs); return s[min(len(s) - 1, int(p / 100.0 * len(s)))]

def run(seed=1, seconds=4 * 3600):
    rep = dict(seed=seed, criterion_kbs=40.0, scenarios=[], levers=LEVERS)
    combos = [(), ("L1_quantise",), ("L2_delta",), ("L3_rate_tier",), ("L4_pax_tier",), ("L1_quantise", "L3_rate_tier"),
              ("L1_quantise", "L2_delta", "L3_rate_tier", "L4_pax_tier")]
    for loss in (0.0, 0.02, 0.05, 0.10):
        for levers in combos:
            xs = series(seed, 8, loss, set(levers), seconds)
            p95 = pct(xs, 95)
            rep["scenarios"].append(dict(players=8, loss=loss, levers=list(levers), p50=round(pct(xs, 50), 1), p95=round(p95, 1), p99=round(pct(xs, 99), 1), max=round(max(xs), 1),
                                         pass_p95=p95 <= 40.0, host_upstream_kbs_p95=round(p95 * 7, 0), host_upstream_mbit_p95=round(p95 * 7 * 8 / 1000, 2)))
    rng0 = random.Random(0)
    rep["sustained_worst"] = []
    for levers in combos:
        v = window_bytes(rng0, 8, 40, 4.0, 0.02, set(levers)); v2 = window_bytes(rng0, 8, 40, 4.0, 0.02, set(levers), aggregate=False)
        rep["sustained_worst"].append(dict(levers=list(levers), kbs=round(v, 1), pass_=v <= 40.0, kbs_no_agg=round(v2, 1), pass_no_agg=v2 <= 40.0))
    rep["burst_sweep"] = []
    for bp in (0.012, 0.03, 0.06, 0.12, 0.25):
        for levers in ((), ("L1_quantise", "L3_rate_tier")):
            xs = series(seed, 8, 0.02, set(levers), seconds // 2, burst_p=bp)
            frac = sum(1 for x in xs if x > 35.0) / len(xs)
            rep["burst_sweep"].append(dict(burst_start_prob_per_s=bp, levers=list(levers), p95=round(pct(xs, 95), 1), p99=round(pct(xs, 99), 1), time_in_burst_pct=round(100 * frac, 1)))
    rep["late_join"] = dict(snapshot_kb=250, spread_seconds={"3": round(250 / 3, 1), "5": 50.0, "10": 25.0},
                            note="Extra host upstream during a late join, KB/s, for one joiner; two simultaneous rejoiners double it. Snapshot must be chunked (SnapshotChunk <=1100 B) and rate-limited so steady-state clients are unaffected.")
    rep["players_scaling"] = []
    for n in (2, 4, 6, 8):
        xs = series(seed, n, 0.02, set(), seconds // 4); rep["players_scaling"].append(dict(players=n, p95=round(pct(xs, 95), 1), max=round(max(xs), 1)))
    return rep

def render(r):
    L = ["# Bandwidth simulation report (model, not measurement)", "", f"Criterion F-028: per-client downstream p95 <= {r['criterion_kbs']} KB/s at 8 players. seed {r['seed']}, 4 h of 1-second windows per row.", "",
         "Levers: " + "; ".join(f"{k} = {v}" for k, v in r["levers"].items()), "",
         "| Loss | Levers | p50 | p95 | p99 | max | p95 pass | Host upstream p95 (7 clients) |", "|---|---|---|---|---|---|---|---|"]
    for s in r["scenarios"]:
        L.append(f"| {int(s['loss']*100)}% | {', '.join(s['levers']) or 'none (baseline)'} | {s['p50']} | {s['p95']} | {s['p99']} | {s['max']} | {'YES' if s['pass_p95'] else 'NO'} | {int(s['host_upstream_kbs_p95'])} KB/s ({s['host_upstream_mbit_p95']} Mbit/s) |")
    L += ["", "## Sustained worst case (all windows at 40 awake objects + 4 KB/s events, 2% loss) - the V2 estimate's definition (V2: 41.3 KB/s)", "", "| Levers | KB/s (one datagram/tick/client) | <= 40 | KB/s if NOT aggregated (one datagram per message kind) | <= 40 |", "|---|---|---|---|---|"]
    for s in r["sustained_worst"]: L.append(f"| {', '.join(s['levers']) or 'none (baseline)'} | {s['kbs']} | {'YES' if s['pass_'] else 'NO'} | {s['kbs_no_agg']} | {'YES' if s['pass_no_agg'] else 'NO'} |")
    L += ["", "**Design rule derived (A06/A10):** all per-tick unreliable state for a client is aggregated into one datagram (fragmenting only above MaxPacketBytes). Without aggregation the baseline exceeds 40 KB/s in the sustained worst case; quantisation (L1) restores compliance. The per-packet overhead constants (IP/UDP 28 B fixed; transport 24 B ASSUMED) must be replaced by S-01 measurements."]
    L += ["", "## How much chaos can the p95 tolerate? (burst frequency sweep, 8 players, 2% loss)", "", "| Burst start prob per s | Levers | p95 | p99 | windows > 35 KB/s |", "|---|---|---|---|---|"]
    for s in r["burst_sweep"]: L.append(f"| {s['burst_start_prob_per_s']} | {', '.join(s['levers']) or 'none'} | {s['p95']} | {s['p99']} | {s['time_in_burst_pct']}% |")
    L += ["", "## Scaling with player count (2% loss, no levers)", "", "| Players | p95 KB/s | max |", "|---|---|---|"]
    for s in r["players_scaling"]: L.append(f"| {s['players']} | {s['p95']} | {s['max']} |")
    L += ["", "## Late join / reconnect storm", "", f"{r['late_join']['note']}", "", "| Spread over | Extra host upstream |", "|---|---|"]
    for k, v in r["late_join"]["spread_seconds"].items(): L.append(f"| {k} s | {v} KB/s |")
    return "\n".join(L)

if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("--seed", type=int, default=1); ap.add_argument("--hours", type=float, default=4.0); ap.add_argument("--json"); ap.add_argument("--md")
    a = ap.parse_args(); rep = run(a.seed, int(a.hours * 3600))
    if a.json: json.dump(rep, open(a.json, "w"), indent=1)
    md = render(rep)
    if a.md: open(a.md, "w").write(md)
    print(md)
