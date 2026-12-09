#!/usr/bin/env python3
"""Parametric capacity model for the V3 plan. All inputs ASSUMED until T004 calibration. Reads v3_schedule.json.
Questions answered: how many concurrent agent-slots does the schedule demand per day, what build/CI load that implies,
what human hours per day are required, and which days exceed stated capacity."""
import json, pathlib, collections, datetime
ROOT = pathlib.Path(__file__).resolve().parents[2]
S = json.load(open(ROOT/"Documentation/Production/data/v3_schedule.json"))
P = dict(duty_factor=0.45, agent_slots=12, productivity_mult=1.0, builds_per_task_day=2.0, build_minutes=9.0, runners=2, human_hours_per_day=4.0,
         human_task_hours=dict(human=6.0, auto=0.06), holiday_human_hours=0.0)
HOL={15,16,17,23}
def run(p=P):
    days=collections.defaultdict(lambda: dict(tasks=0, human_h=0.0))
    for t in S["tasks"].values():
        for d in range(t["start"], t["done"]+1):
            days[d]["tasks"]+=1
            days[d]["human_h"]+= (p["human_task_hours"]["human"]/max(1,t["done"]-t["start"]+1) if t["kind"]=="human" else p["human_task_hours"]["auto"])
    rows=[]
    for d in range(1,31):
        x=days[d]; builds=x["tasks"]*p["builds_per_task_day"]; runner_h=builds*p["build_minutes"]/60/p["runners"]
        cap_h=p["holiday_human_hours"] if d in HOL else p["human_hours_per_day"]
        rows.append(dict(day=d, tasks=x["tasks"], slots_needed=round(x["tasks"]*p["duty_factor"]/p["productivity_mult"],1), agent_over=x["tasks"]*p["duty_factor"]/p["productivity_mult"]>p["agent_slots"],
                         runner_hours=round(runner_h,1), runner_over=runner_h>20, human_need=round(x["human_h"],1), human_cap=cap_h, human_over=x["human_h"]>cap_h))
    return rows
if __name__=="__main__":
    rows=run(); out=ROOT/"Reports"; out.mkdir(exist_ok=True)
    json.dump(dict(params=P, rows=rows), open(out/"capacity_model.json","w"), indent=1)
    L=["# Capacity model (V3)","","ASSUMED inputs: "+json.dumps(P),"","| Day | Active tasks | Agent slots needed | Over agent cap | Runner hours/runner | Over 20 h | Human h need | Human h cap | Over |","|---|---|---|---|---|---|---|---|---|"]
    for r in rows: L.append(f"| D{r['day']} | {r['tasks']} | {r['slots_needed']} | {'**YES**' if r['agent_over'] else 'no'} | {r['runner_hours']} | {'**YES**' if r['runner_over'] else 'no'} | {r['human_need']} | {r['human_cap']} | {'**YES**' if r['human_over'] else 'no'} |")
    # sensitivity: slots 8..24, mult 0.5..1.5
    L+=["","## Sensitivity: days over agent cap","","| agent slots | mult 0.5 | 0.75 | 1.0 | 1.5 |","|---|---|---|---|---|"]
    for sl in (8,12,16,24):
        cells=[]
        for m in (0.5,0.75,1.0,1.5):
            q=dict(P, agent_slots=sl, productivity_mult=m); cells.append(str(sum(r["agent_over"] for r in run(q))))
        L.append(f"| {sl} | "+" | ".join(cells)+" |")
    L+=["","Reading: 'Active tasks' counts every task whose window covers the day; duty_factor (ASSUMED 0.45) is the share of a window a task actually occupies an agent slot (windows include slack and waiting); the productivity multiplier is the unmeasured quantity T004 must calibrate.", ""]
    open(out/"capacity_model.md","w").write("\n".join(L))
    peak=max(rows,key=lambda r:r["tasks"]); print("peak active tasks",peak["tasks"],"on D",peak["day"]); print("days over agent cap:",[r["day"] for r in rows if r["agent_over"]]); print("days over human cap:",[r["day"] for r in rows if r["human_over"]]); print("days over runner cap:",[r["day"] for r in rows if r["runner_over"]])
