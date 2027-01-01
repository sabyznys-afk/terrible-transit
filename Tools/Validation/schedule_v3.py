#!/usr/bin/env python3
"""
V3 schedule reconstruction.  Input: Documentation/Production/data/v2_baseline.json (parsed from the V2 execution board + tracker).
Output: Documentation/Production/data/v3_schedule.json  (tasks, dates, float, gates, change log).

Rules (every change is logged with a reason; nothing is removed):
  R1  Dependency semantics: a dependent may START against a contract stub, but may not FINISH earlier than
      (last dependency finish + integration lag).  Lag = 2 days when the dependent lasts >= 4 days, else 0.   [V2 had lag 0 -> 5 tasks had <=1 day]
  R2  J07 'regression pass 1' depended on A14/E10 which finish the day before it; split final verification into J07b.
  R3  New tasks close gaps found in the audit (multiplayer recovery, QA classes, build farm, human sessions, early store page).
  R4  Gates are COMPUTED from the tasks in their scope (max finish), never asserted.
  R5  Human sessions never fall on 24-26 Dec or 1 Jan.
Run:  python schedule_v3.py [--check]
"""
import json, sys, datetime, pathlib, copy, collections
ROOT = pathlib.Path(__file__).resolve().parents[2]
V2 = json.load(open(ROOT / "Documentation/Production/data/v2_baseline.json"))
D1 = datetime.date(2026, 12, 10)
HOLIDAY_DAYS = {15, 16, 17, 23}          # 24,25,26 Dec, 1 Jan
HORIZON = 30
LAG_OVERRIDE = {'J08': 0}   # RC checklist only aggregates results of tasks that each carry their own integration lag
def lag_for(t):
    if t['id'] in LAG_OVERRIDE: return LAG_OVERRIDE[t['id']]
    return 2 if (t['done']-t['start']+1) >= 4 and not (t['kind']=='human' and t['start']==t['done']) else 0
def review_day(day):
    while day in HOLIDAY_DAYS: day += 1
    return day
def dt(day): return D1 + datetime.timedelta(days=day - 1)
def label(day): return f"D{day} {dt(day):%a %d %b}"

def T(id, name, lane, deps, s, d, kind="auto", out="", acc="", ver="", integ="", feature=None):
    return dict(id=id, name=name, lane=lane, deps=deps, start=s, done=d, kind=kind, output=out, accept=acc, verify=ver, integ=integ, feature=feature, new=True)

NEW = [
 T("T005","Studio environment and build farm baseline: PC audit, Unity+Hub, git+LFS, gh, self-hosted runner, worktree farm, backups","WS-0 Orchestration: Orchestrator + human (H-2)",[],1,2,"human",
   "Audited PC, runner online, worktree script","Tools/Build/verify_env.ps1 passes; Unity batchmode compile exits 0 on the runner","Script output committed to Reports/","Merge to main only via queue", "F-191"),
 T("O01","Owner decision batch 1 (OD-01..OD-08: Stars rule, fare vs crew size, abandon rule, Chaos Dial range, rank names source, event list source, Unity licence seat, public release target)","WS-0 Orchestration: Owner",[],1,3,"human",
   "Decisions recorded in MASTER_DECISIONS.md","Every OD marked DECIDED or DEFAULTED-with-owner-ack","Decision records exist","Blocks E02/E03/E05 if open past D3","F-192"),
 T("M01","Build farm expansion: additional Unity build machines or cloud runners + per-worktree Library cache strategy","WS-J QA/CI/Automation: Claude-QA-1 + owner (resource approval)",["T005","T004"],3,8,"human",
   "N Unity runners per capacity model","PR queue wait <= 30 min at peak load","Queue metrics over 24 h","Runners registered, required on merge queue","F-191"),
 T("A18","Malformed-message handling: EnvelopeValidator in Unity, per-peer strikes/kick, protocol fuzz corpus in CI","WS-A Netcode and Session: Claude-NET-1/2 + AG-local (2-PC tests)",["A02"],4,9,"auto",
   "Validator wired into session layer; fuzz CI job","200k fuzz inputs never throw; 3 strikes in 10 s => Malformed disconnect","Fuzz job + adversarial RPC tests","Implements ISessionService; contract tests green","F-190"),
 T("A15","Simultaneous-interaction arbitration: host-sequenced claims/leases for stations, grab, doors, seats","WS-A Netcode and Session: Claude-NET-1/2 + AG-local (2-PC tests)",["A02","C01"],6,11,"auto",
   "Arbitration module + scenario tests","Two clients claim same object same tick: exactly one wins, loser gets denial within 1 RTT; no dual ownership in 10k trials","Net harness at RTT 0/100/200","Implements ISessionService; contract tests green","F-187"),
 T("A17","Reward idempotency and stale-state rejection: rewardId ledger, state epoch counters, host-authoritative ledgers","WS-A Netcode and Session: Claude-NET-1/2 + AG-local (2-PC tests)",["E02","A02"],8,13,"auto",
   "Ledger + epoch checks","Replayed/duplicated reward messages pay once in 1000 forced duplicates; stale-epoch message rejected","Adversarial suite + rejoin tests","Uses IEconomyService.AwardFare(rewardId)","F-189"),
 T("A16","Partial boarding transaction and late-join consistency: boarding txn log, snapshot+delta, ownership of in-transit passengers","WS-A Netcode and Session: Claude-NET-1/2 + AG-local (2-PC tests)",["D03","A06"],10,15,"auto",
   "Boarding txn + join-in-boarding handling","Join/leave/disconnect during boarding of 40 pax: 0 lost, 0 duplicated passengers in 200 trials","Scenario suite (J14)","Implements ISessionService; contract tests green","F-188"),
]
NEW = [n for n in NEW if n]
NEW += [
 T("J09","Save migration tests: golden fixtures per format version, forward/backward compat, Cloud path kill tests","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["E06","E07"],12,18,"auto",
   "Fixture set + migration job","Every released format version loads and migrates; future-version file never overwritten","Fixture job in nightly","Jobs required on merge queue","F-180"),
 T("J10","Independent security review: RPC validation, rate limits, save tampering, telemetry privacy (reviewer agent separate from implementers + human skim)","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["A12","A17","A18"],18,24,"auto",
   "Security report with findings closed or accepted","0 open High; every Medium has owner+date","Report + re-test","Findings tracked on board","F-181"),
 T("J11","Content consistency validator: cross-references events, VFX, audio, loc keys, rule cards, achievements, cosmetics, routes","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["J02","D01","E03","L01"],8,26,"auto",
   "Validator + CI job","0 orphan or missing IDs across content sets at freeze","CI job on every content PR","Jobs required on merge queue","F-182"),
 T("J14","Multiplayer recovery scenario suite: executes scenarios in Tests/Multiplayer/scenarios.json with bots","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["A07","A08","A15","A16","A17"],12,20,"auto",
   "Scenario runner + report","All scenarios pass at 2/4/8 players; failures block merge","Nightly job","Jobs required on merge queue","F-185"),
 T("J15","Accessibility verification: independent run of the full checklist plus Deck legibility script","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["F05","F07"],18,26,"auto",
   "Checklist report","100 percent of checklist items pass or have a recorded owner waiver","Independent agent + human spot check","Findings tracked on board","F-186"),
 T("J12","Clean-machine install/uninstall/first-run test (Windows Sandbox or VM, Steam client only, no dev tools)","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["J01","T005"],24,28,"auto",
   "Report + screen recording","Fresh machine: install, launch, play shift, quit, uninstall without errors","Scripted run + O08 human check","Jobs required on merge queue","F-183"),
 T("J13","Long-session stability: 8 h soak, memory and handle growth, repeated save/load and join/leave cycles","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["A13"],23,28,"auto",
   "Soak report","No crash, memory growth <= 5 percent per hour after warmup, 0 desync > 2 s","Soak log","Jobs required on merge queue","F-184"),
 T("J07b","Final regression on freeze build plus fix verification (2/3/4/6/8 players, saves, perf, 40 pax)","WS-J QA/CI/Automation: Claude-QA-1/2 + AG-local (build farm)",["J07","A14","E10","J12"],27,29,"auto",
   "QA report vs thresholds","S1=0; S2=0 in last 3 days; all gate E carry-overs closed","Report vs QA doc thresholds","Tag rc candidate only if green","F-194"),
 T("I08","Early store page v1: text, screenshots, capsules, placeholder trailer; submit for Steam store review, then Post as Coming Soon","WS-I Steam and Platform: Claude-STM-1 + human (account steps)",["I01","G04","G02"],8,14,"human",
   "Store page submitted and approved","Coming Soon live by D18 so the 14-day rule can be met","Steamworks checklist + review state","Behind IPlatformService; secrets in CI vault only","F-193"),
 T("O03","Playtest session 1 (Sat 19 Dec): driver feel, stations, 4+ friends","WS-0 Orchestration: Owner + testers",["A04","C10","C11","C13","F02"],10,10,"human","Notes + telemetry","Feel notes S-03 rated; defects logged","Session report","Defects triaged within 24 h","F-192"),
 T("O04","Playtest session 2 (Wed 23 Dec) + Steam Deck hardware check (H-6)","WS-0 Orchestration: Owner + testers",["A05","C14","F03"],14,14,"human","Notes + Deck report","6 players; Deck controls verified on hardware","Session report","Defects triaged within 24 h","F-192"),
 T("O05","Playtest session 3 (Mon 28 Dec): 8 players, tutorial cold-group test, station polish notes","WS-0 Orchestration: Owner + testers",["C05","F04","A07","A08"],19,19,"human","Notes + telemetry","Cold group of 4 completes tutorial in <= 10 min","Session report","Defects triaged within 24 h","F-192"),
 T("O06","Playtest session 4 (Wed 30 Dec): content wave 1, economy feel, store page review (H-4)","WS-0 Orchestration: Owner + testers",["K04","E04c","D04c"],21,21,"human","Notes + telemetry","Stage 1-3 playable end to end; store page approved or fixes listed","Session report","Defects triaged within 24 h","F-192"),
 T("O07","Playtest session 5 (Mon 4 Jan): freeze candidate, Deck final check","WS-0 Orchestration: Owner + testers",["K05","G09","G06","A14"],26,26,"human","Notes + Deck report","No S1; S2 list <= 25","Session report","Defects triaged within 24 h","F-192"),
 T("O08","Playtest session 6 (Thu 7 Jan): RC smoke on clean machine plus final owner approval inputs","WS-0 Orchestration: Owner + testers",["J12","I07"],29,29,"human","Notes","RC plays 1 full shift at 2 and 8 players on clean machine","Session report","Go/no-go input","F-192"),
]
NEWFEATURES = {
 "F-180":("Process","Save migration and forward/backward compatibility fixtures","J09"),
 "F-181":("Process","Independent security review of netcode, saves, telemetry","J10"),
 "F-182":("Process","Content consistency validation across all content sets","J11"),
 "F-183":("Process","Clean-machine install, first-run and uninstall","J12"),
 "F-184":("Process","Long-session (8 h) stability and leak detection","J13"),
 "F-185":("Net","Multiplayer recovery scenario suite","J14"),
 "F-186":("UI","Accessibility independent verification","J15"),
 "F-187":("Net","Simultaneous-interaction arbitration","A15"),
 "F-188":("Net","Partial boarding and late-join consistency","A16"),
 "F-189":("Net","Reward idempotency and stale-state rejection","A17"),
 "F-190":("Net","Malformed-message handling and protocol fuzzing","A18"),
 "F-191":("Process","Studio environment, build farm and worktree infrastructure","T005, M01"),
 "F-192":("Process","Owner decisions and human playtest/review calendar","O01, O03, O04, O05, O06, O07, O08"),
 "F-193":("Platform","Early store page and Coming Soon (14-day Steam rule)","I08"),
 "F-194":("Process","Final regression on freeze build and fix verification","J07b"),
}
GATES = {
 "A (Spikes)":              ["A01","B01","T003","T004","T005","G01","O01"],
 "B (Core loop integrated)":["A02","A03","A04","A05","C10","C11","C12","C13","C14","C15","C16","C17","C05","C04","F02","B04","D03","E03"],
 "C (Systems complete)":    ["E02","E05","E06","E07","E08","E09","A07","A08","A10","A11","A12","A15","A16","A17","A18","B05","B06","F05","F03","J04","J09","I02","I03"],
 "D1 (Core content complete)":["K02","K03","K04","D04a","D04b","D04c","E04a","E04b","E04c","E04d","G04","G05","G10","G11","G07","G08","H02","H03","H04","D06","A13","F06","F04","I06","I08","O05"],
 "D2 (Full content complete)":["K05","G06","G09","G12","C07","D05","C06","F07","H05","K08","B07","D07","B08"],
 "E (Freeze)":              ["K06","E10","A14","D05","K08","J07","J10","J11","J14","J15","G13","F08","O07"],
 "F (RC candidate)":        ["J07b","I07","J12","J13","J08","O08"],
}
def dep_done(t, tasks): return max((tasks[d]["done"] for d in t["deps"] if d in tasks), default=0)

LEVEL_ACCEPT = {   # DR-0009
    "E01": "20 levels tabled and tested; playtest pass aims: about 90-70 % (L1-5), 5 % or less (L16-20)",
    "E05": "All 20 levels open from the start (owner 2026-12-18, DR-0014), each with its best result, plus free drive; rank and garage gates as in DR-0009",
    "E10": "Playtested level pass rates near the DR-0009 aims",
}
def build():
    tasks = {}
    for tid, t in V2["tasks"].items():
        n = dict(t); n["orig_start"], n["orig_done"] = t["start"], t["done"]; n["kind"] = "human" if any(x in (t.get("verify","")+t.get("integ","")+t.get("lane","")) for x in ("H-","human")) and tid[0] in "IFG" else "auto"
        n["new"] = False; n["reasons"] = []; n["feature"] = None; tasks[tid] = n
    for t in NEW:
        n = dict(t); n["orig_start"] = n["orig_done"] = None; n["reasons"] = ["NEW: " + t["name"][:70]]; tasks[t["id"]] = n
    # L1: the owner approved about 20 failable levels instead of 4 stages (2026-12-16, DR-0009; old texts are recorded there)
    for tid, accept in LEVEL_ACCEPT.items():
        tasks[tid]["accept"] = accept
        tasks[tid]["reasons"].append("L1: acceptance rewritten for the level design (DR-0009)")
        if tid == "E05": tasks[tid]["reasons"].append("L2: all levels open from the start (DR-0014)")
    # R2: split J07
    old = tasks["J07"]["deps"]
    tasks["J07"]["deps"] = [d for d in old if d not in ("A14", "E10")]
    tasks["J07"]["reasons"].append("R2: deps A14/E10 moved to J07b (they finish after J07's original end; pass 1 verifies matrix/saves/perf on the nightly build)")
    # J08 gains verification dependencies
    tasks["J08"]["deps"] = sorted(set(tasks["J08"]["deps"]) | {"J07b", "J12", "J13", "J10", "J11", "J14", "J15", "O08"})
    tasks["J08"]["reasons"].append("R3: RC checklist now requires J07b, J12, J13, J10, J11, J14, J15, O08")
    tasks["I07"]["deps"] = sorted(set(tasks["I07"]["deps"]) | {"I08"})
    tasks["I07"]["reasons"].append("R3: build review needs the store page submitted first (Steamworks rule)")
    for tid in ("A06","A12","D03","E05"):   # tracker features already map; just record new dependents (informational)
        pass
    # R1: integration lag, iterate to fixpoint
    changed = True; it = 0
    while changed and it < 50:
        changed = False; it += 1
        for t in tasks.values():
            if t["kind"] == "human" and t["start"] == t["done"]: continue
            need = dep_done(t, tasks) + lag_for(t)
            if t["done"] < need and dep_done(t, tasks) > 0:
                t["reasons"].append(f"R1: finish D{t['done']} -> D{need} (needs >= {lag_for(t)} integration days after last dependency D{dep_done(t, tasks)})")
                t["done"] = need; changed = True
    return tasks

def float_analysis(tasks):
    succ = collections.defaultdict(list)
    for t in tasks.values():
        for d in t["deps"]: succ[d].append(t["id"])
    LF = {}
    def lf(tid):
        if tid in LF: return LF[tid]
        best = HORIZON
        for s in succ[tid]:
            sd = tasks[s]; lag = lag_for(sd)
            best = min(best, lf(s) - lag)
        LF[tid] = best; return best
    for tid in tasks: lf(tid)
    return {tid: LF[tid] - tasks[tid]["done"] for tid in tasks}

def critical_chain(tasks, flt):
    # follow zero-float tasks from the latest finisher backwards through the dependency that is binding
    end = max((t for t in tasks.values() if flt[t["id"]] == 0), key=lambda t: (t["done"], t["id"]))
    chain = [end["id"]]; cur = end
    while cur["deps"]:
        cands = [tasks[d] for d in cur["deps"] if d in tasks]
        nxt = max(cands, key=lambda t: (t["done"], flt[t["id"]] == 0))
        chain.append(nxt["id"]); cur = nxt
    return list(reversed(chain))

def checks(tasks, gates):
    errs = []
    for t in tasks.values():
        for d in t["deps"]:
            if d not in tasks: errs.append(f"{t['id']} unknown dep {d}")
            elif tasks[d]["done"] > t["done"]: errs.append(f"{t['id']} finishes before dep {d}")
        if t["done"] > HORIZON: errs.append(f"{t['id']} beyond Day {HORIZON}: D{t['done']}")
        if t["start"] > t["done"]: errs.append(f"{t['id']} start>done")
        if t["kind"] == "human" and t["start"] == t["done"] and t["done"] in HOLIDAY_DAYS: errs.append(f"{t['id']} human session on a holiday {label(t['done'])}")
    for g, items in gates.items():
        for i in items:
            if i not in tasks: errs.append(f"gate {g} references unknown {i}")
    return errs

def main():
    tasks = build(); flt = float_analysis(tasks)
    for tid, t in tasks.items(): t["float"] = flt[tid]
    gates = {}
    for g, items in GATES.items():
        gates[g] = dict(day=review_day(max(tasks[i]["done"] for i in items)), work_done=max(tasks[i]["done"] for i in items), driver=max(items, key=lambda i: tasks[i]["done"]), tasks=items)
    errs = checks(tasks, GATES)
    chain = critical_chain(tasks, flt)
    feats = copy.deepcopy(V2["features"])
    for fid, (cat, name, tasklist) in NEWFEATURES.items():
        feats[fid] = dict(id=fid, cat=cat, name=name, v2ms="V3", plan="Added in V3 audit", lever="-", tasks=[x.strip() for x in tasklist.split(",")], due="", status="NOT STARTED", new=True)
    out = dict(tasks=tasks, gates=gates, features=feats, critical_chain=chain, errors=errs,
               counts=dict(v2_tasks=len(V2["tasks"]), v3_tasks=len(tasks), v2_features=len(V2["features"]), v3_features=len(feats)))
    json.dump(out, open(ROOT / "Documentation/Production/data/v3_schedule.json", "w", newline="\n"), indent=1)
    print("tasks", len(V2["tasks"]), "->", len(tasks), "| features", len(V2["features"]), "->", len(feats))
    moved = [t for t in tasks.values() if not t["new"] and t["done"] != t["orig_done"]]
    print("original tasks whose finish moved:", [(t["id"], t["orig_done"], t["done"]) for t in moved])
    print("gates:"); [print(f"  {g}: {label(v['day'])}  (driver {v['driver']})") for g, v in gates.items()]
    print("critical chain:", " -> ".join(chain))
    print("zero-float tasks:", sorted(t for t, f in flt.items() if f == 0))
    print("errors:", errs if errs else "none")
    if "--check" in sys.argv and errs: sys.exit(1)
if __name__ == "__main__": main()
