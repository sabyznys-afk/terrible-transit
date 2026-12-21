#!/usr/bin/env python3
"""H02/H04: every sound action id has a clip AND a place in the game code that plays it. Standard library only; works on LFS pointers.

An id counts as played when a non-test script either names it literally, or calls the helper of its family (ids built at run time from
an enum or a table, e.g. AudioActionIds.EventTell(e.Spec.Id)). Comments do not count. This is a STATIC check: it shows that the code
exists, not that a run reaches it or that anybody has heard it. The tables below are the honest exceptions; the check fails as soon
as one of them stops being true, so they cannot go stale.

Usage: check_emitters.py [--root PATH] [--self-test] [-q]
"""
import argparse, json, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
CODE = ("Game/Assets/Scripts", "Game/Assets/Audio/Scripts")
# files that only define names or placeholder samples: naming an id or an enum value there plays nothing
NOT_EMITTERS = ("AudioActionMap.cs", "PlaceholderSounds.cs")

# No code plays these, because the game has no such action. id -> (reason, pattern of the call that would make it possible)
NO_EMITTER = {}
# Code plays these, but the game cannot reach that code today.
DORMANT = {}
# Ids taken out of the catalogue because no game action can make them (build_catalogue.py leaves them out). The check fails when the
# pattern appears in the code: then the action exists and the id has to come back. Their candidate clips stay on disk, unused.
REMOVED = {
    "sfx.station.navigator.detour_choose": ("there are no detours in the game: nothing calls NavigatorLogic.Choose", r"Navigator\.Choose\s*\("),
    "sfx.station.door.ramp_out": ("no action deploys the ramp: SetRamp(true) has no caller", r"SetRamp\s*\(\s*true"),
    "sfx.station.door.ramp_in": ("the ramp is never out, so it is never retracted", r"SetRamp\s*\(\s*true"),
    "sfx.station.door.safety_close": ("the bus is held while the door is not closed, so it never has to close itself: nothing calls DoorLogic.SafetyClose", r"\.SafetyClose\s*\("),
    "sfx.station.driver.shift_up": ("no bus has a manual gearbox", r"Mode\s*=\s*TransmissionMode\.Manual\s*[,;}]"),
    "sfx.station.driver.shift_down": ("no bus has a manual gearbox", r"Mode\s*=\s*TransmissionMode\.Manual\s*[,;}]"),
    "sfx.road.blown_fuse.avoid": ("a blown fuse always lands: it has no avoided outcome", r"BlownFuse:[^\n]*Avoided"),
    "sfx.road.flat_tyre.avoid": ("a flat tyre always lands: it has no avoided outcome", r"FlatTyre:[^\n]*Avoided"),
    "sfx.level.fail.bus_destroyed": ("the game always reports the bus as healthy (BusHealth01 = 1)", r"BusHealth01\s*=(?!>)(?![=\s]*1f\b)"),
}
FAMILIES = (
    (r"sfx\.evt\.[a-z_]+\.tell$", [r"AudioActionIds\.EventTell\("]),
    (r"sfx\.evt\.[a-z_]+\.active$", [r"AudioActionIds\.EventActive\("]),
    (r"sfx\.evt\.(resolved|failed)$", [r"AudioActionIds\.EventResult\("]),
    (r"sfx\.road\.[a-z_]+\.(warn|hit|avoid)$", [r"AudioActionIds\.RoadEvent\([^)]*\"{last}\""]),
    (r"sfx\.ui\.screen\.[a-z_]+$", [r"AudioActionIds\.Screen\("]),
    (r"sfx\.ui\.nav\.[a-z_]+$", [r"AudioActionIds\.UiNav\("]),
    (r"sfx\.bus\.fail\.[a-z_]+$", [r"AudioActionIds\.BusFail\("]),
    (r"sfx\.level\.fail\.[a-z_]+$", [r"AudioActionIds\.LevelFail\("]),
    (r"sfx\.recovery\.[a-z_]+$", [r"AudioActionIds\.Recovery\("]),
    (r"loop\.sky\.[a-z_]+$", [r"AudioActionIds\.Sky\("]),
    (r"bark\.[a-z_]+$", [r"AudioActionIds\.Bark\("]),
)
# the pieces without which none of the emitters above reaches a speaker
PLUMBING = (r"_actionReader\.Read\(", r"bool PlayAction\(string", r"TickActionAudio\(\);", r"SyncActionAudio\(\);")


def strip_comments(text):
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return re.sub(r"(?m)//.*$", "", text)


def code_of(root):
    parts = []
    for base in CODE:
        for p in sorted((pathlib.Path(root) / base).rglob("*.cs")):
            if "/Tests/" in p.as_posix() or p.name in NOT_EMITTERS:
                continue
            parts.append(strip_comments(p.read_text(encoding="utf-8-sig", errors="replace")))
    return "\n".join(parts)


def pascal(snake):
    return "".join(w[:1].upper() + w[1:] for w in snake.split("_"))


def played(id_, code):
    """True when the code has a place that plays this id."""
    if '"%s"' % id_ in code:
        return True
    last = id_.rsplit(".", 1)[-1]
    if id_.startswith("sfx.game."):
        return re.search(r"\bGameSound\.%s\b" % pascal(last), code) is not None
    if id_.startswith("loop.game."):
        return re.search(r"\bGameLoop\.%s\b" % pascal(last), code) is not None
    for shape, needs in FAMILIES:
        if re.match(shape, id_):
            return all(re.search(n.replace("{last}", last), code) for n in needs)
    return False


def clip_files(id_, group):
    if id_.startswith("bark."):
        return ["bark/bark_%s_v%d.wav" % (id_[5:], v) for v in (1, 2, 3)]
    return ["%s/%s.wav" % (group, id_.replace(".", "_"))]


def check(ids, code, has_file):
    """ids: [(id, group)]. Returns the list of problems."""
    problems = []
    known = {i for i, _ in ids}
    for i, (reason, pattern) in sorted(REMOVED.items()):
        if i in known:
            problems.append("%s: listed as REMOVED but still in the catalogue" % i)
        if re.search(pattern, code):
            problems.append("%s: now possible (%s), put it back in the catalogue and take it off REMOVED" % (i, pattern))
    for i in sorted((set(NO_EMITTER) | set(DORMANT)) - known):
        problems.append("listed exception is not in the catalogue: " + i)
    for plumbing in PLUMBING:
        if not re.search(plumbing, code):
            problems.append("the action sound path is broken: nothing matches " + plumbing)
    for id_, group in ids:
        for f in clip_files(id_, group):
            if not has_file("Game/Assets/Audio/Candidates/" + f):
                problems.append("%s: no clip %s" % (id_, f))
        if id_ in NO_EMITTER:
            reason, pattern = NO_EMITTER[id_]
            if re.search(pattern, code):
                problems.append("%s: now possible (%s), wire it and take it off NO_EMITTER" % (id_, pattern))
            if played(id_, code):
                problems.append("%s: has an emitter, take it off NO_EMITTER" % id_)
        elif not played(id_, code):
            problems.append("%s: no code plays it" % id_)
        if id_ in DORMANT and re.search(DORMANT[id_][1], code):
            problems.append("%s: now reachable, take it off DORMANT" % id_)
    return problems


def self_test():
    saved = [dict(t) for t in (NO_EMITTER, DORMANT, REMOVED)]
    try:
        for table in (NO_EMITTER, DORMANT, REMOVED):
            table.clear()
        NO_EMITTER["sfx.x.close"] = ("no action", r"\.SafetyClose\s*\(")
        DORMANT["sfx.x.gear"] = ("unreachable", r"Mode\s*=\s*TransmissionMode\.Manual\s*[,;}]")
        REMOVED["sfx.x.ramp"] = ("no ramp", r"SetRamp\s*\(\s*true")
        _self_test()
    finally:
        for table, was in zip((NO_EMITTER, DORMANT, REMOVED), saved):
            table.clear(); table.update(was)
    print("check_emitters self-test: PASS")
    return 0


def _self_test():
    plumbing = "_actionReader.Read(s); public bool PlayAction(string a) TickActionAudio(); SyncActionAudio();\n"
    ids = [("sfx.station.roof.load", "station"), ("sfx.evt.fog.tell", "event"), ("bark.carl", "bark")]
    good = plumbing + 'Add("sfx.station.roof.load"); AudioActionIds.EventTell(x); AudioActionIds.Bark(y);'
    extra = [(i, "station") for i in list(NO_EMITTER) + list(DORMANT)]
    good += "".join('Add("%s");' % i for i in DORMANT)
    all_files = lambda f: True
    assert check(ids + extra, good, all_files) == [], check(ids + extra, good, all_files)
    assert any("no code plays" in p for p in check(ids + extra, good.replace("AudioActionIds.EventTell(x);", ""), all_files))
    assert any("no code plays" in p for p in check(ids + extra, good.replace('Add("sfx.station.roof.load");', ""), all_files))
    assert not played("sfx.station.roof.load", strip_comments('// "sfx.station.roof.load"\n/* "sfx.station.roof.load" */'))
    assert any("no clip" in p for p in check(ids + extra, good, lambda f: not f.endswith("bark_carl_v2.wav")))
    assert any("now possible" in p for p in check(ids + extra, good + " door.SafetyClose(v);", all_files))
    assert any("now reachable" in p for p in check(ids + extra, good + " s.Mode = TransmissionMode.Manual;", all_files))
    assert any("broken" in p for p in check(ids + extra, good.replace("TickActionAudio();", ""), all_files))
    assert any("put it back" in p for p in check(ids + extra, good + " door.SetRamp(true, 0f);", all_files))
    assert any("still in the catalogue" in p for p in check(ids + extra + [("sfx.x.ramp", "station")], good, all_files))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=str(ROOT))
    ap.add_argument("--self-test", action="store_true")
    ap.add_argument("-q", "--quiet", action="store_true")
    a = ap.parse_args()
    if a.self_test:
        return self_test()
    root = pathlib.Path(a.root)
    cat = json.loads((root / "Documentation/AUDIO_ACTION_CATALOGUE.json").read_text(encoding="utf-8"))
    ids = [(x["id"], x["group"]) for x in cat["actions"]]
    problems = check(ids, code_of(root), lambda f: (root / f).is_file())
    if not a.quiet:
        for name, table in (("NO code plays these (the action does not exist)", NO_EMITTER), ("code exists but the game cannot reach it", DORMANT),
                            ("removed from the catalogue", REMOVED)):
            print(name + ":")
            for i, (reason, _) in table.items():
                print("  - %s: %s" % (i, reason))
    for p in problems:
        print("PROBLEM:", p)
    print("%s: %d of %d action ids have a clip and code that plays it (%d of those dormant); %d cannot" % (
        "FAIL" if problems else "PASS", len(ids) - len(NO_EMITTER), len(ids), len(DORMANT), len(NO_EMITTER)))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
