# Bandwidth simulation report (model, not measurement)

Criterion F-028: per-client downstream p95 <= 40.0 KB/s at 8 players. seed 1, 4 h of 1-second windows per row.

Levers: L1_quantise = object/root state 18 B -> 12 B (16-bit quantised pos/rot); L2_delta = skip unchanged awake objects: 35 percent of object updates suppressed; L3_rate_tier = far objects (half of awake) at 10 Hz instead of 20 Hz; L4_pax_tier = 28 seated/kinematic passengers at 5 Hz instead of 10 Hz

| Loss | Levers | p50 | p95 | p99 | max | p95 pass | Host upstream p95 (7 clients) |
|---|---|---|---|---|---|---|---|
| 0% | none (baseline) | 22.4 | 33.2 | 35.2 | 36.1 | YES | 232 KB/s (1.86 Mbit/s) |
| 0% | L1_quantise | 19.4 | 27.7 | 29.1 | 29.9 | YES | 194 KB/s (1.55 Mbit/s) |
| 0% | L2_delta | 20.8 | 28.9 | 30.2 | 31.0 | YES | 202 KB/s (1.62 Mbit/s) |
| 0% | L3_rate_tier | 21.3 | 30.1 | 31.7 | 32.5 | YES | 211 KB/s (1.69 Mbit/s) |
| 0% | L4_pax_tier | 21.0 | 31.8 | 33.8 | 34.7 | YES | 222 KB/s (1.78 Mbit/s) |
| 0% | L1_quantise, L3_rate_tier | 18.7 | 25.6 | 26.7 | 27.4 | YES | 179 KB/s (1.43 Mbit/s) |
| 0% | L1_quantise, L2_delta, L3_rate_tier, L4_pax_tier | 16.5 | 21.8 | 23.0 | 23.5 | YES | 152 KB/s (1.22 Mbit/s) |
| 2% | none (baseline) | 22.5 | 33.6 | 35.3 | 36.2 | YES | 235 KB/s (1.88 Mbit/s) |
| 2% | L1_quantise | 19.5 | 27.8 | 29.2 | 30.0 | YES | 195 KB/s (1.56 Mbit/s) |
| 2% | L2_delta | 20.8 | 29.3 | 30.5 | 31.1 | YES | 205 KB/s (1.64 Mbit/s) |
| 2% | L3_rate_tier | 21.3 | 30.5 | 31.8 | 32.6 | YES | 213 KB/s (1.71 Mbit/s) |
| 2% | L4_pax_tier | 21.0 | 32.2 | 33.9 | 34.8 | YES | 225 KB/s (1.8 Mbit/s) |
| 2% | L1_quantise, L3_rate_tier | 18.7 | 25.4 | 26.8 | 27.6 | YES | 178 KB/s (1.42 Mbit/s) |
| 2% | L1_quantise, L2_delta, L3_rate_tier, L4_pax_tier | 16.6 | 22.0 | 23.1 | 23.6 | YES | 154 KB/s (1.23 Mbit/s) |
| 5% | none (baseline) | 22.5 | 33.7 | 35.5 | 36.3 | YES | 236 KB/s (1.88 Mbit/s) |
| 5% | L1_quantise | 19.5 | 27.9 | 29.3 | 30.1 | YES | 196 KB/s (1.56 Mbit/s) |
| 5% | L2_delta | 20.9 | 29.1 | 30.5 | 31.3 | YES | 204 KB/s (1.63 Mbit/s) |
| 5% | L3_rate_tier | 21.4 | 30.5 | 32.0 | 32.8 | YES | 213 KB/s (1.71 Mbit/s) |
| 5% | L4_pax_tier | 21.0 | 32.2 | 34.1 | 34.9 | YES | 225 KB/s (1.8 Mbit/s) |
| 5% | L1_quantise, L3_rate_tier | 18.8 | 25.8 | 27.1 | 27.7 | YES | 181 KB/s (1.45 Mbit/s) |
| 5% | L1_quantise, L2_delta, L3_rate_tier, L4_pax_tier | 16.6 | 22.2 | 23.3 | 23.8 | YES | 155 KB/s (1.24 Mbit/s) |
| 10% | none (baseline) | 22.6 | 33.5 | 35.7 | 36.7 | YES | 234 KB/s (1.87 Mbit/s) |
| 10% | L1_quantise | 19.6 | 28.0 | 29.6 | 30.4 | YES | 196 KB/s (1.57 Mbit/s) |
| 10% | L2_delta | 21.0 | 29.4 | 30.9 | 31.6 | YES | 206 KB/s (1.65 Mbit/s) |
| 10% | L3_rate_tier | 21.4 | 30.8 | 32.2 | 33.1 | YES | 215 KB/s (1.72 Mbit/s) |
| 10% | L4_pax_tier | 21.1 | 32.0 | 34.2 | 35.2 | YES | 224 KB/s (1.79 Mbit/s) |
| 10% | L1_quantise, L3_rate_tier | 18.9 | 26.0 | 27.3 | 28.0 | YES | 182 KB/s (1.46 Mbit/s) |
| 10% | L1_quantise, L2_delta, L3_rate_tier, L4_pax_tier | 16.7 | 22.2 | 23.5 | 24.1 | YES | 155 KB/s (1.24 Mbit/s) |

## Sustained worst case (all windows at 40 awake objects + 4 KB/s events, 2% loss) - the V2 estimate's definition (V2: 41.3 KB/s)

| Levers | KB/s (one datagram/tick/client) | <= 40 | KB/s if NOT aggregated (one datagram per message kind) | <= 40 |
|---|---|---|---|---|
| none (baseline) | 35.6 | YES | 41.9 | NO |
| L1_quantise | 29.4 | YES | 35.6 | YES |
| L2_delta | 30.6 | YES | 36.8 | YES |
| L3_rate_tier | 32.0 | YES | 38.3 | YES |
| L4_pax_tier | 34.2 | YES | 40.5 | NO |
| L1_quantise, L3_rate_tier | 27.0 | YES | 33.2 | YES |
| L1_quantise, L2_delta, L3_rate_tier, L4_pax_tier | 23.1 | YES | 29.3 | YES |

**Design rule derived (A06/A10):** all per-tick unreliable state for a client is aggregated into one datagram (fragmenting only above MaxPacketBytes). Without aggregation the baseline exceeds 40 KB/s in the sustained worst case; quantisation (L1) restores compliance. The per-packet overhead constants (IP/UDP 28 B fixed; transport 24 B ASSUMED) must be replaced by S-01 measurements.

## How much chaos can the p95 tolerate? (burst frequency sweep, 8 players, 2% loss)

| Burst start prob per s | Levers | p95 | p99 | windows > 35 KB/s |
|---|---|---|---|---|
| 0.012 | none | 33.7 | 35.3 | 1.7% |
| 0.012 | L1_quantise, L3_rate_tier | 25.1 | 26.7 | 0.0% |
| 0.03 | none | 34.7 | 35.8 | 3.5% |
| 0.03 | L1_quantise, L3_rate_tier | 26.5 | 27.2 | 0.0% |
| 0.06 | none | 35.2 | 35.9 | 6.6% |
| 0.06 | L1_quantise, L3_rate_tier | 26.9 | 27.4 | 0.0% |
| 0.12 | none | 35.5 | 36.0 | 10.5% |
| 0.12 | L1_quantise, L3_rate_tier | 27.0 | 27.4 | 0.0% |
| 0.25 | none | 35.6 | 36.1 | 15.7% |
| 0.25 | L1_quantise, L3_rate_tier | 27.1 | 27.5 | 0.0% |

## Scaling with player count (2% loss, no levers)

| Players | p95 KB/s | max |
|---|---|---|
| 2 | 29.9 | 32.6 |
| 4 | 31.2 | 33.8 |
| 6 | 32.7 | 35.0 |
| 8 | 33.8 | 36.2 |

## Late join / reconnect storm

Extra host upstream during a late join, KB/s, for one joiner; two simultaneous rejoiners double it. Snapshot must be chunked (SnapshotChunk <=1100 B) and rate-limited so steady-state clients are unaffected.

| Spread over | Extra host upstream |
|---|---|
| 3 s | 83.3 KB/s |
| 5 s | 50.0 KB/s |
| 10 s | 25.0 KB/s |