# MASTER_DECISIONS
Open decisions the owner must settle (O01, due D3). Defaults are ASSUMED and used if undecided with owner acknowledgement.
| ID | Decision | Default used if undecided | Blocks |
|---|---|---|---|
| OD-01 | Stars rule | mean of per-station scores (rule "mean3") | E02 |
| OD-02 | Fare vs crew size | fare scales sublinearly with crew | E02/E03 |
| OD-03 | Abandon-shift rule | allowed after 50 percent of shift, no fare | E05 |
| OD-04 | Chaos Dial range | 0..1 | D-lane events |
| OD-05 | Rank names source | agent-written, owner reviews | E-lane |
| OD-06 | Event list source | agent-expanded from V2 list | D-lane |
| OD-07 | Unity licence seat(s) for runner(s) | single Personal seat on owner PC; verify terms | M01/J-lane |
| OD-08 | Public release target | RC on D30; release date is the owner's call after Steam review | I-lane |
## Decision log (owner)

| Date | Decision | Record | Reviewed commit |
|---|---|---|---|
| 2026-12-10 | 14.5 m City Bus, 24 seats, eight physical crew stations: approved as architecture and layout | DR-0004 | 4394107 |
| 2026-12-10 | G01 visual direction "Toybox Transit": approved; acceptance criteria stay mandatory; no asset approved | DR-0005 | 4394107 |

Decision records live in `Documentation/Decisions/`.
