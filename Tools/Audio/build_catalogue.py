#!/usr/bin/env python3
"""H02/H04: build Documentation/AUDIO_ACTION_CATALOGUE.json from the REAL game code. Standard library only.

Lists come from the source (enums, EventCatalog.Add ids, archetype ids, menu screens). Station, passenger, level and recovery
actions that are methods rather than enums are listed in HAND_TABLE below; each row names the code symbol that proves the
action exists, and this script fails if that symbol is not found in that file, so a rename or removal is noticed.

Usage: build_catalogue.py [--root PATH] [--check] [--self-test]
  (no flag)  write the catalogue.   --check  exit 1 if the file on disk differs from what the code gives now (stale).
"""
import argparse, json, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
SCRIPTS = "Game/Assets/Scripts"
OUT = "Documentation/AUDIO_ACTION_CATALOGUE.json"


def snake(s):
    return re.sub(r"(?<!^)(?=[A-Z])", "_", s).lower()


def read(root, rel):
    return (pathlib.Path(root) / rel).read_text(encoding="utf-8", errors="replace")


def enum_members(root, rel, name):
    txt = read(root, rel)
    m = re.search(r"enum\s+" + re.escape(name) + r"\b[^{]*\{(.*?)\}", txt, re.S)
    if not m:
        raise SystemExit(f"enum {name} not found in {rel}")
    body = re.sub(r"//[^\n]*", "", m.group(1))
    body = re.sub(r"/\*.*?\*/", "", body, flags=re.S)
    out = []
    for part in body.split(","):
        part = part.strip().split("=")[0].strip()
        if part:
            out.append(part)
    return out


def used_outside(root, qualified, skip_rel):
    """True when `GameSound.X` appears in a .cs file other than the file that defines the sound (a sign something plays it)."""
    base = pathlib.Path(root) / SCRIPTS
    for p in base.rglob("*.cs"):
        if p.as_posix().endswith(skip_rel):
            continue
        if "/Tests/" in p.as_posix():
            continue
        if qualified in p.read_text(encoding="utf-8", errors="replace"):
            return True
    return False


# (group, id suffix, trigger text, source file under Game/Assets/Scripts, proof symbol in that file, kind)
HAND_TABLE = [
    ("station.driver", "shift_up", "Driver shifts a manual gearbox up", "Stations/StationLogic.cs", "ShiftUp", "oneshot"),
    ("station.driver", "shift_down", "Driver shifts a manual gearbox down", "Stations/StationLogic.cs", "ShiftDown", "oneshot"),
    ("station.driver", "speed_near", "Driver HUD enters the near-limit state", "Stations/DriverHudModel.cs", "Near", "oneshot"),
    ("station.driver", "speed_over", "Driver HUD enters the over-limit state", "Stations/DriverHudModel.cs", "Over", "oneshot"),
    ("station.navigator", "callout", "Navigator call-out for an event ahead", "Stations/StationLogic.cs", "CallOut", "oneshot"),
    ("station.navigator", "detour_choose", "Navigator picks a detour", "Stations/StationLogic.cs", "DetourOption", "oneshot"),
    ("station.conductor", "ticket_serve", "Conductor serves the next ticket", "Stations/StationLogic.cs", "ServeNext", "oneshot"),
    ("station.conductor", "dispute_open", "A fare dispute opens", "Stations/StationLogic.cs", "DisputeState", "oneshot"),
    ("station.conductor", "dispute_resolve", "Conductor resolves a dispute", "Stations/StationLogic.cs", "Resolve", "oneshot"),
    ("station.conductor", "dispute_escalate", "A dispute escalates unresolved", "Stations/StationLogic.cs", "Escalated", "oneshot"),
    ("station.door", "jammed", "Door jams", "Stations/StationLogic.cs", "Jammed", "oneshot"),
    ("station.door", "ramp_out", "Ramp deployed", "Stations/StationLogic.cs", "SetRamp", "oneshot"),
    ("station.door", "ramp_in", "Ramp retracted", "Stations/StationLogic.cs", "RampDeployed", "oneshot"),
    ("station.door", "safety_close", "Door closes itself because the bus moves", "Stations/StationLogic.cs", "SafetyClose", "oneshot"),
    ("station.mechanic", "cool", "Mechanic cools the engine", "Stations/StationLogic.cs", "Cool", "oneshot"),
    ("station.mechanic", "refuel", "Mechanic refuels", "Stations/StationLogic.cs", "Refuel", "oneshot"),
    ("station.mechanic", "replace_tyre", "Mechanic replaces a tyre", "Stations/StationLogic.cs", "ReplaceTyre", "oneshot"),
    ("station.mechanic", "replace_fuse", "Mechanic replaces the fuse", "Stations/StationLogic.cs", "ReplaceFuse", "oneshot"),
    ("station.mechanic", "fault_fuse", "A fuse blows", "Stations/StationLogic.cs", "MechanicFault", "oneshot"),
    ("station.mechanic", "fault_tyre", "A tyre goes flat", "Stations/StationLogic.cs", "TyreFlat", "oneshot"),
    ("station.mechanic", "fault_overheat", "The engine overheats", "Stations/StationLogic.cs", "Overheating", "oneshot"),
    ("station.roof", "load", "Luggage loaded on the roof", "Stations/StationLogic.cs", "Load", "oneshot"),
    ("station.roof", "strap", "Luggage strapped", "Stations/StationLogic.cs", "Strap", "oneshot"),
    ("station.roof", "unload", "Luggage unloaded", "Stations/StationLogic.cs", "Unload", "oneshot"),
    ("station.roof", "item_lost", "A roof item falls off", "Game/ShiftView.cs", "RoofLost", "oneshot"),
    ("station.entertainer", "mode_off", "Entertainer switches music off", "Stations/StationLogic.cs", "EntertainerMode", "oneshot"),
    ("station.entertainer", "mode_radio", "Entertainer switches the radio on", "Stations/StationLogic.cs", "Radio", "oneshot"),
    ("station.entertainer", "mode_karaoke", "Entertainer starts karaoke", "Stations/StationLogic.cs", "Karaoke", "oneshot"),
    ("station.entertainer", "mode_pa", "Entertainer opens the PA", "Stations/StationLogic.cs", "PaCooldown", "oneshot"),
    ("station.supervisor", "stamp_uphold", "Supervisor upholds a rule-card dispute", "Stations/StationLogic.cs", "Upheld", "oneshot"),
    ("station.supervisor", "stamp_overrule", "Supervisor overrules a dispute", "Stations/StationLogic.cs", "Overruled", "oneshot"),
    ("station.supervisor", "stamps_out", "Supervisor has no stamps left", "Stations/StationLogic.cs", "StampsLeft", "oneshot"),
    ("station.supervisor", "rest_call", "Supervisor calls a rest", "Stations/StationLogic.cs", "CallRest", "oneshot"),
    ("station.crew", "interact", "A player uses a station or object", "Stations/IInteractable.cs", "InteractAction", "oneshot"),
    ("station.crew", "take_station", "A player takes a station", "Stations/StationBase.cs", "StationBase", "oneshot"),
    ("station.crew", "grab", "A player picks something up", "Stations/GrabThrow.cs", "TryGrab", "oneshot"),
    ("station.crew", "drop", "A player puts something down", "Stations/GrabThrow.cs", "Drop", "oneshot"),
    ("station.crew", "throw", "A player throws what they carry", "Stations/GrabThrow.cs", "Throw", "oneshot"),
    ("station.crew", "denied", "An action is refused (too far, too heavy, no stamps)", "Stations/GrabThrow.cs", "Denied", "oneshot"),
    ("ui.setting", "volume_step", "A volume step changes in Settings", "Game/GameSettings.cs", "Volume01", "oneshot"),
    ("ui.setting", "toggle_on", "A setting switches on", "Game/GameSettings.cs", "Captions", "oneshot"),
    ("ui.setting", "toggle_off", "A setting switches off", "Game/GameSettings.cs", "Captions", "oneshot"),
    ("ui.menu", "denied", "A menu action is refused", "UI/MenuFlow.cs", "ConnectionError", "oneshot"),
    ("passenger", "board", "A passenger boards", "Passengers/PassengerSimulation.cs", "Boarding", "oneshot"),
    ("passenger", "sit", "A passenger sits down", "Passengers/PassengerSimulation.cs", "Seated", "oneshot"),
    ("passenger", "stand", "A passenger stands", "Passengers/PassengerSimulation.cs", "Standing", "oneshot"),
    ("passenger", "agitated", "A passenger turns agitated", "Passengers/PassengerSimulation.cs", "Agitated", "oneshot"),
    ("passenger", "alight", "A passenger gets off", "Passengers/PassengerSimulation.cs", "Alighted", "oneshot"),
    ("passenger", "complain", "Escalation: complain", "Passengers/PassengerBehaviour.cs", "Complain", "oneshot"),
    ("passenger", "block_door", "Escalation: block the door", "Passengers/PassengerBehaviour.cs", "BlockDoor", "oneshot"),
    ("passenger", "leave_early", "Escalation: leave early", "Passengers/PassengerBehaviour.cs", "LeaveEarly", "oneshot"),
    ("passenger", "call_supervisor", "Escalation: call the supervisor", "Passengers/PassengerBehaviour.cs", "CallSupervisor", "oneshot"),
    ("passenger", "knocked", "A passenger is hit by a suitcase", "Game/ShiftView.cs", "BagKnocks", "oneshot"),
    ("level", "start", "A level or shift starts", "Levels/LevelRun.cs", "LevelStatus", "oneshot"),
    ("level", "pass", "A level is passed", "Levels/LevelRun.cs", "Passed", "oneshot"),
    ("level", "stars_1", "Results show 1 star", "Game/ShiftView.cs", "Stars", "oneshot"),
    ("level", "stars_2", "Results show 2 stars", "Game/ShiftView.cs", "Stars", "oneshot"),
    ("level", "stars_3", "Results show 3 stars", "Game/ShiftView.cs", "Stars", "oneshot"),
    ("level", "promoted", "The company is promoted", "Game/ShiftView.cs", "Promoted", "oneshot"),
]


def build(root=ROOT):
    root = pathlib.Path(root)
    rows = []

    def add(id_, group, trigger, source, kind="oneshot", wired=False, **extra):
        r = {"id": id_, "group": group, "kind": kind, "trigger": trigger, "source": source, "wired_in_game": wired}
        r.update(extra)
        rows.append(r)

    ps = SCRIPTS + "/Game/PlaceholderSounds.cs"
    for m in enum_members(root, ps, "GameSound"):
        add("sfx.game." + snake(m), "game", "GameSound." + m + " (existing placeholder, played by AudioCues / GameAudio)", ps,
            wired=used_outside(root, "GameSound." + m, "Game/PlaceholderSounds.cs"))
    for m in enum_members(root, ps, "GameLoop"):
        add("loop.game." + snake(m), "game", "GameLoop." + m + " (existing placeholder bed)", ps, kind="loop",
            wired=used_outside(root, "GameLoop." + m, "Game/PlaceholderSounds.cs"))

    ec = SCRIPTS + "/Events/EventCatalog.cs"
    ids = re.findall(r'Add\(l,\s*"([a-z_]+)"', read(root, ec))
    for i in ids:
        add(f"sfx.evt.{i}.tell", "event", f"Event '{i}' warning phase (EventPhase.Tell)", ec)
        add(f"sfx.evt.{i}.active", "event", f"Event '{i}' takes effect (EventPhase.Active)", ec)
    for r in ("resolved", "failed"):
        add("sfx.evt." + r, "event", "Any event ends " + r + " (EventResult)", SCRIPTS + "/Events/EventRunner.cs")

    sk = SCRIPTS + "/Game/ShiftEvents.cs"
    for k in enum_members(root, sk, "ShiftEventKind"):
        for ph, txt in (("warn", "warned (RoadWarnings)"), ("hit", "lands (RoadHits)"), ("avoid", "avoided (RoadAvoids)")):
            add(f"sfx.road.{snake(k)}.{ph}", "road", f"Road event {k} {txt}", sk)

    bd = SCRIPTS + "/Sim/BusDamage.cs"
    for s in enum_members(root, bd, "BusSystem"):
        add("sfx.bus.fail." + snake(s), "bus", f"Bus system {s} fails (ShiftView.Broken)", bd)

    for g, suf, trig, src, sym, kind in HAND_TABLE:
        add(f"sfx.{g}.{suf}", g.split(".")[0], trig, SCRIPTS + "/" + src, kind=kind, proof=sym)

    mf = SCRIPTS + "/UI/MenuFlow.cs"
    for s in enum_members(root, mf, "Screen"):
        add("sfx.ui.screen." + snake(s), "ui", f"Menu screen {s} opens", mf)
    for a in enum_members(root, SCRIPTS + "/UI/UiFramework.cs", "UiAction"):
        add("sfx.ui.nav." + snake(a), "ui", f"UiAction.{a}", SCRIPTS + "/UI/UiFramework.cs")

    lr = SCRIPTS + "/Levels/LevelRun.cs"
    for r in enum_members(root, lr, "LevelFailReason"):
        if r != "None":
            add("sfx.level.fail." + snake(r), "level", f"Level failed: {r}", lr)

    rw = SCRIPTS + "/Recovery/RecoveryWatchdog.cs"
    for s in enum_members(root, rw, "RecoveryStep"):
        if s != "None":
            add("sfx.recovery." + snake(s), "recovery", f"Recovery order {s}", rw)

    lt = SCRIPTS + "/Levels/LevelTable.cs"
    for s in enum_members(root, lt, "LevelSky"):
        add("loop.sky." + snake(s), "level", f"Ambience bed for level sky {s}", lt, kind="loop")

    ab = SCRIPTS + "/Passengers/ArchetypeBehaviours.cs"
    arch = re.findall(r'ArchetypeId\s*=>\s*"([a-z_]+)"', read(root, ab))
    for a in arch:
        add("bark." + a, "bark", f"Passenger archetype '{a}' bark set (3 variants)", ab, kind="bark", variants=3)

    # prove the hand table against the code
    for g, suf, trig, src, sym, kind in HAND_TABLE:
        if not re.search(r"\b" + re.escape(sym) + r"\b", read(root, SCRIPTS + "/" + src)):
            raise SystemExit(f"catalogue proof failed: symbol '{sym}' not found in {src} (row sfx.{g}.{suf})")
    seen = set()
    for r in rows:
        if r["id"] in seen:
            raise SystemExit("duplicate id " + r["id"])
        seen.add(r["id"])
    if len(ids) != 36:
        raise SystemExit(f"expected 36 events from EventCatalog, found {len(ids)}")
    if len(arch) != 16:
        raise SystemExit(f"expected 16 archetypes, found {len(arch)}")
    rows.sort(key=lambda r: r["id"])
    counts = {}
    for r in rows:
        counts[r["group"]] = counts.get(r["group"], 0) + 1
    return {
        "schema": 1,
        "task": "H02/H04",
        "note": "Generated by Tools/Audio/build_catalogue.py from the game code. Do not edit by hand. wired_in_game is true only "
                "when a non-test script outside PlaceholderSounds.cs references the sound enum value; all others have NO "
                "emitter in the game yet.",
        "count": len(rows),
        "by_group": dict(sorted(counts.items())),
        "actions": rows,
    }


def dumps(cat):
    return json.dumps(cat, indent=1, ensure_ascii=True) + "\n"


def self_test():
    import tempfile
    with tempfile.TemporaryDirectory() as d:
        d = pathlib.Path(d)
        (d / SCRIPTS / "Game").mkdir(parents=True)
        for rel in ("Events", "Passengers", "Sim", "UI", "Levels", "Recovery", "Stations"):
            (d / SCRIPTS / rel).mkdir(parents=True)
        e = enum_members  # enum parser: comments and values are ignored
        (d / "x.cs").write_text("public enum Q { A, /*c*/ B = 3, // note\n C }")
        assert e(d, "x.cs", "Q") == ["A", "B", "C"], e(d, "x.cs", "Q")
        assert snake("TooManyMissedStops") == "too_many_missed_stops" and snake("PA") == "p_a"
        (d / "bad.cs").write_text("class A{}")
        try:
            enum_members(d, "bad.cs", "Missing")
            raise AssertionError("missing enum must fail")
        except SystemExit:
            pass
    c = build(ROOT)
    assert c["count"] == len(c["actions"]) and c["count"] > 200
    assert len({a["id"] for a in c["actions"]}) == c["count"]
    assert sum(1 for a in c["actions"] if a["kind"] == "bark") == 16
    print("build_catalogue self-test: PASS")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=str(ROOT))
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args()
    if a.self_test:
        self_test()
        return 0
    cat = build(a.root)
    p = pathlib.Path(a.root) / OUT
    if a.check:
        if not p.exists() or p.read_text(encoding="utf-8") != dumps(cat):
            print("FAIL: " + OUT + " is stale; run Tools/Audio/build_catalogue.py")
            return 1
        print(f"PASS: catalogue up to date ({cat['count']} action ids)")
        return 0
    p.write_text(dumps(cat), encoding="utf-8", newline="\n")
    print(f"wrote {OUT}: {cat['count']} action ids {cat['by_group']}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
