# Capacity model (V3)

ASSUMED inputs: {"duty_factor": 0.45, "agent_slots": 12, "productivity_mult": 1.0, "builds_per_task_day": 2.0, "build_minutes": 9.0, "runners": 2, "human_hours_per_day": 4.0, "human_task_hours": {"human": 6.0, "auto": 0.06}, "holiday_human_hours": 0.0}

| Day | Active tasks | Agent slots needed | Over agent cap | Runner hours/runner | Over 20 h | Human h need | Human h cap | Over |
|---|---|---|---|---|---|---|---|---|
| D1 | 16 | 7.2 | no | 2.4 | no | 9.7 | 4.0 | **YES** |
| D2 | 21 | 9.5 | no | 3.1 | no | 11.2 | 4.0 | **YES** |
| D3 | 26 | 11.7 | no | 3.9 | no | 10.4 | 4.0 | **YES** |
| D4 | 27 | 12.2 | **YES** | 4.0 | no | 6.2 | 4.0 | **YES** |
| D5 | 34 | 15.3 | **YES** | 5.1 | no | 6.7 | 4.0 | **YES** |
| D6 | 40 | 18.0 | **YES** | 6.0 | no | 7.3 | 4.0 | **YES** |
| D7 | 36 | 16.2 | **YES** | 5.4 | no | 5.9 | 4.0 | **YES** |
| D8 | 46 | 20.7 | **YES** | 6.9 | no | 8.8 | 4.0 | **YES** |
| D9 | 42 | 18.9 | **YES** | 6.3 | no | 6.6 | 4.0 | **YES** |
| D10 | 53 | 23.9 | **YES** | 8.0 | no | 15.4 | 4.0 | **YES** |
| D11 | 41 | 18.4 | **YES** | 6.2 | no | 7.2 | 4.0 | **YES** |
| D12 | 45 | 20.2 | **YES** | 6.8 | no | 9.4 | 4.0 | **YES** |
| D13 | 42 | 18.9 | **YES** | 6.3 | no | 9.2 | 4.0 | **YES** |
| D14 | 46 | 20.7 | **YES** | 6.9 | no | 16.2 | 4.0 | **YES** |
| D15 | 37 | 16.7 | **YES** | 5.5 | no | 8.1 | 0.0 | **YES** |
| D16 | 36 | 16.2 | **YES** | 5.4 | no | 8.9 | 0.0 | **YES** |
| D17 | 30 | 13.5 | **YES** | 4.5 | no | 6.9 | 0.0 | **YES** |
| D18 | 35 | 15.8 | **YES** | 5.2 | no | 8.0 | 4.0 | **YES** |
| D19 | 28 | 12.6 | **YES** | 4.2 | no | 11.3 | 4.0 | **YES** |
| D20 | 34 | 15.3 | **YES** | 5.1 | no | 7.6 | 4.0 | **YES** |
| D21 | 25 | 11.2 | no | 3.8 | no | 12.2 | 4.0 | **YES** |
| D22 | 28 | 12.6 | **YES** | 4.2 | no | 7.4 | 4.0 | **YES** |
| D23 | 22 | 9.9 | no | 3.3 | no | 5.5 | 0.0 | **YES** |
| D24 | 23 | 10.3 | no | 3.5 | no | 5.6 | 4.0 | **YES** |
| D25 | 17 | 7.7 | no | 2.5 | no | 2.7 | 4.0 | no |
| D26 | 19 | 8.6 | no | 2.9 | no | 10.6 | 4.0 | **YES** |
| D27 | 10 | 4.5 | no | 1.5 | no | 4.2 | 4.0 | **YES** |
| D28 | 6 | 2.7 | no | 0.9 | no | 2.3 | 4.0 | no |
| D29 | 4 | 1.8 | no | 0.6 | no | 6.2 | 4.0 | **YES** |
| D30 | 2 | 0.9 | no | 0.3 | no | 0.1 | 4.0 | no |

## Sensitivity: days over agent cap

| agent slots | mult 0.5 | 0.75 | 1.0 | 1.5 |
|---|---|---|---|---|
| 8 | 27 | 26 | 24 | 18 |
| 12 | 26 | 23 | 18 | 7 |
| 16 | 24 | 18 | 11 | 0 |
| 24 | 18 | 7 | 0 | 0 |

Reading: 'Active tasks' counts every task whose window covers the day; duty_factor (ASSUMED 0.45) is the share of a window a task actually occupies an agent slot (windows include slack and waiting); the productivity multiplier is the unmeasured quantity T004 must calibrate.
