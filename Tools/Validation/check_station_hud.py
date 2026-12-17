#!/usr/bin/env python3
"""F03 legibility script: station HUDs, Needs Board and ping wheel at 1280x800 (stdlib only, read-only).

Reads the layout DATA in Game/Assets/Scripts/UI/Hud/HudCatalogue.cs (one parsable line per text element), the UiTokens (font sizes and colours in
UI/UiFramework.cs) and the string tables (Game/Assets/UI/Localization/Tables/en.txt, cs.txt plus the proposed Scripts/UI/Hud/hud_strings.en-cs.txt) and checks,
independently of the C# HudLegibility class (two implementations of the same rules, so one can catch the other's mistake):
  - smallest text >= 14 px at 1280x800 (the reference canvas scale is 1);
  - contrast of every element colour against the opaque plate: >= 4.5, or >= 3.0 for text of 24 px or more (WCAG 2.x);
  - every element inside its plate (8 px padding) and, for new panels, inside the 5 percent safe area (64 x 40 px);
  - no overlap between elements of a panel (except members of the same exclusive group), and no overlap of a plate with the areas other layers use;
  - text fit estimate in en and cs: characters x font px x 0.55 against the box width, lines against the box height ({n} replaced by "100");
  - every key has en and cs text with the same placeholders;
  - reuses check_font_sizes.scan on the whole project and fails if any of the F03 builder files has an offending font size.
It is a STATIC check of data. It does not render pixels, does not know real glyph widths or fallback fonts (cs diacritics, ru, zh), and cannot judge
text drawn straight on the 3D view (the driver HUD has no plate: reported as UNVERIFIED, never as passed). A person must still look at it ("Legibility script + review").
Usage: check_station_hud.py [--self-test] [root]
"""
import importlib.util, math, pathlib, re, sys, tempfile

MIN_PX = 14; SAFE = (64, 40); SCREEN = (1280, 800); PAD = 8; GLYPH_EM = 0.55; LINE_EM = 1.2; LARGE_PX = 24
HERE = pathlib.Path(__file__).resolve().parent
BUILDERS = ("StationHudView.cs", "NeedsBoardView.cs", "PingWheelView.cs", "HudUi.cs")


def read(p): return pathlib.Path(p).read_text(encoding="utf-8-sig", errors="replace")


def lin(c): c /= 255.0; return c / 12.92 if c <= 0.03928 else ((c + 0.055) / 1.055) ** 2.4
def lum(argb): return 0.2126 * lin((argb >> 16) & 255) + 0.7152 * lin((argb >> 8) & 255) + 0.0722 * lin(argb & 255)
def ratio(a, b): la, lb = lum(a), lum(b); return (max(la, lb) + 0.05) / (min(la, lb) + 0.05)
def overlap(a, b): return a[0] < b[0] + b[2] and b[0] < a[0] + a[2] and a[1] < b[1] + b[3] and b[1] < a[1] + a[3]
def inside(o, r, pad=0): return r[0] >= o[0] + pad and r[1] >= o[1] + pad and r[0] + r[2] <= o[0] + o[2] - pad and r[1] + r[3] <= o[1] + o[3] - pad


def load_tokens(root):
    t = read(root / "Game/Assets/Scripts/UI/UiFramework.cs")
    sizes = [int(x) for x in re.findall(r"\d+", re.search(r"FontSizes\s*=\s*\{([^}]*)\}", t).group(1))]
    cols = {n: int(v, 16) for n, v in re.findall(r"\b(\w+)\s*=\s*0x([0-9A-Fa-f]{8})", re.search(r"public const uint ([^;]*);", t).group(0))}
    return sizes, cols


ELEM = re.compile(r'new HudElementSpec\("([^"]+)",\s*"([^"]+)",\s*(\d+),\s*UiTokens\.(\w+),\s*new HudRect\((\d+),\s*(\d+),\s*(\d+),\s*(\d+)\)(?:,\s*"([^"]*)")?\)')
PANEL = re.compile(r'new HudPanelSpec\("([^"]+)",\s*new HudRect\((\d+),\s*(\d+),\s*(\d+),\s*(\d+)\),\s*(true|false)')
KEEP = re.compile(r"KeepOut\s*=\s*new\[\]\s*\{(.*?)\};", re.S)


def parse_catalogue(root):
    t = read(root / "Game/Assets/Scripts/UI/Hud/HudCatalogue.cs")
    panels = []
    marks = [(m.start(), m) for m in PANEL.finditer(t)]
    for i, (pos, m) in enumerate(marks):
        end = marks[i + 1][0] if i + 1 < len(marks) else len(t)
        els = [dict(id=e.group(1), key=e.group(2), font=int(e.group(3)), col=e.group(4), rect=tuple(int(e.group(k)) for k in (5, 6, 7, 8)), ex=e.group(9))
               for e in ELEM.finditer(t[pos:end])]
        panels.append(dict(id=m.group(1), plate=tuple(int(m.group(k)) for k in (2, 3, 4, 5)), external=m.group(6) == "true", els=els))
    keep = [tuple(int(x) for x in r) for r in re.findall(r"new HudRect\((\d+),\s*(\d+),\s*(\d+),\s*(\d+)\)", KEEP.search(t).group(1))]
    return panels, keep


def read_table(path, block=None):
    d = {}; on = block is None
    for raw in read(path).splitlines():
        line = raw.strip()
        if line.startswith("# ----"): on = block is None or line[6:].strip() == block; continue
        if not on or not line or line.startswith("#"): continue
        if " = " in line: k, v = line.split(" = ", 1); d[k] = v
    return d


def load_lang(root, lang):
    d = read_table(root / f"Game/Assets/UI/Localization/Tables/{lang}.txt")
    d.update(read_table(root / "Game/Assets/Scripts/UI/Hud/hud_strings.en-cs.txt", lang)); return d


def holes(s): return sorted(re.findall(r"\{\d+\}", s))


def check(root):
    issues, unverified = [], []; n = 0
    sizes, cols = load_tokens(root); panels, keep = parse_catalogue(root)
    plate_col = cols["Surface"]
    if len(panels) != 10: issues.append(f"expected 10 panels (8 stations, needs, ping), found {len(panels)}")
    langs = {l: load_lang(root, l) for l in ("en", "cs")}
    for p in panels:
        has_plate = p["plate"][2] > 0
        for l, tab in langs.items():
            for e in p["els"]:
                who = f"{p['id']}/{l} {e['id']}"; n += 1
                px = sizes[e["font"]]
                if px < MIN_PX: issues.append(f"{who}: font {px} px below {MIN_PX}")
                if has_plate:
                    need = 3.0 if px >= LARGE_PX else 4.5; got = ratio(cols[e["col"]], plate_col)
                    if got < need: issues.append(f"{who}: contrast {got:.2f} below {need}")
                    if not inside(p["plate"], e["rect"], PAD): issues.append(f"{who}: box {e['rect']} leaves the plate {p['plate']}")
                else: unverified.append(f"{who}: no plate, contrast against the 3D view cannot be computed")
                if not p["external"] and not inside((SAFE[0], SAFE[1], SCREEN[0] - 2 * SAFE[0], SCREEN[1] - 2 * SAFE[1]), e["rect"]): issues.append(f"{who}: box {e['rect']} outside the safe area")
                if e["rect"][0] < 0 or e["rect"][1] < 0 or e["rect"][0] + e["rect"][2] > SCREEN[0] or e["rect"][1] + e["rect"][3] > SCREEN[1]: issues.append(f"{who}: box outside the screen")
                txt = tab.get(e["key"])
                if not txt: issues.append(f"{who}: no {l} text for {e['key']}"); continue
                s = re.sub(r"\{\d+\}", "100", txt)
                lines = math.ceil(len(s) / max(1.0, e["rect"][2] / (px * GLYPH_EM))); room = math.floor(e["rect"][3] / (px * LINE_EM))
                if lines > room:
                    msg = f"{who}: '{s}' needs {lines} line(s), box holds {room}"
                    (unverified.append("ESTIMATED OVERFLOW (layout is older code) " + msg) if p["external"] else issues.append(msg))
        for i, a in enumerate(p["els"]):
            for b in p["els"][i + 1:]:
                if a["ex"] and a["ex"] == b["ex"]: continue
                if overlap(a["rect"], b["rect"]): issues.append(f"{p['id']}: {a['id']} overlaps {b['id']}")
    live = [p for p in panels if p["plate"][2] > 0 and not p["external"]]
    for p in panels:
        if p["external"]: unverified.append(f"{p['id']}: laid out by older code (DriverHudView); overlap with other layers is not checked")
    for i, a in enumerate(live):
        for k in keep:
            if overlap(a["plate"], k): issues.append(f"{a['id']}: plate {a['plate']} overlaps an area used by the shift HUD or captions {k}")
        for b in live[i + 1:]:
            both_station = a["id"] not in ("needs", "ping") and b["id"] not in ("needs", "ping")
            if not both_station and overlap(a["plate"], b["plate"]): issues.append(f"{a['id']} overlaps {b['id']}")
    keys = {e["key"] for p in panels for e in p["els"]}
    for k in sorted(keys):
        en, cs = langs["en"].get(k), langs["cs"].get(k)
        if en and cs and holes(en) != holes(cs): issues.append(f"placeholders differ for {k}: en {holes(en)} cs {holes(cs)}")
    return issues, unverified, n, len(panels)


def font_scan(root):
    spec = importlib.util.spec_from_file_location("check_font_sizes", HERE / "check_font_sizes.py"); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)
    res = m.scan(root)
    mine = [x for x in res["offenders"] if any(b in x for b in BUILDERS)]
    unresolved = [x for x in res["unresolved"] if any(b in x for b in BUILDERS)]
    return mine, unresolved, len(res["offenders"])


def report(root):
    issues, unverified, n, npanels = check(root)
    mine, unresolved, total_off = font_scan(root)
    for x in issues: print("ISSUE:", x)
    for x in mine: print("ISSUE (check_font_sizes):", x)
    seen = set()
    for x in unverified:
        if x not in seen: seen.add(x); print("UNVERIFIED:", x)
    for x in unresolved: print("NOTE (font size is a runtime token lookup; checked through the catalogue instead):", x)
    print(f"check_station_hud: {npanels} panels, {n} element/language checks, {len(issues) + len(mine)} issues, {len(seen)} unverified items; "
          f"check_font_sizes over the whole project: {total_off} offenders (F03 builder files: {len(mine)})")
    print("check_station_hud: static data check only; a person must still review the HUDs on screen (1280x800) and the cs/ru/zh fallback glyphs")
    return 1 if issues or mine else 0


def self_test():
    base = pathlib.Path(__file__).resolve().parents[2]
    with tempfile.TemporaryDirectory() as t:
        root = pathlib.Path(t)
        def w(rel, text): p = root / rel; p.parent.mkdir(parents=True, exist_ok=True); p.write_text(text, encoding="utf-8")
        w("Game/Assets/Scripts/UI/UiFramework.cs", "class T { public const uint Surface = 0xFF2A2A45, Text = 0xFFF5F5F5, Dim = 0xFF3A3A55; public static readonly int[] FontSizes = { 12, 14, 16, 20, 28, 40 }; }\n")
        w("Game/Assets/UI/Localization/Tables/en.txt", "k.a = Hello {0}\nk.long = " + "x" * 80 + "\n")
        w("Game/Assets/UI/Localization/Tables/cs.txt", "k.a = Ahoj {0} {1}\nk.long = " + "x" * 80 + "\n")
        w("Game/Assets/Scripts/UI/Hud/hud_strings.en-cs.txt", "# ---- en\n# ---- cs\n")
        cat = ('class C { static readonly IReadOnlyList<HudRect> KeepOut = new[] { new HudRect(300, 100, 50, 50) };\n'
               'new HudPanelSpec("p1", new HudRect(64, 100, 336, 100), false, new[] {\n'
               ' new HudElementSpec("p1.a", "k.a", 0, UiTokens.Text, new HudRect(80, 110, 300, 20)),\n'          # font 12
               ' new HudElementSpec("p1.b", "k.a", 2, UiTokens.Dim, new HudRect(80, 140, 300, 20)),\n'           # contrast
               ' new HudElementSpec("p1.c", "k.long", 2, UiTokens.Text, new HudRect(80, 165, 300, 20)),\n'       # fit
               ' new HudElementSpec("p1.d", "k.a", 2, UiTokens.Text, new HudRect(80, 170, 400, 20)),\n'          # leaves plate + overlaps c
               '}),\n'
               'new HudPanelSpec("p2", new HudRect(0, 0, 0, 0), true, new[] {\n'
               ' new HudElementSpec("p2.a", "k.a", 3, UiTokens.Text, new HudRect(32, 600, 300, 30)),\n'
               '}), }\n')
        w("Game/Assets/Scripts/UI/Hud/HudCatalogue.cs", cat)
        issues, unv, n, np = check(root)
        text = "\n".join(issues)
        for need in ("p1/en p1.a: font 12", "p1/en p1.b: contrast", "p1/en p1.c: 'xxx", "p1/en p1.d: box (80, 170, 400, 20) leaves the plate", "p1: p1.c overlaps p1.d", "p1.d overlaps" if False else "p1: plate", "placeholders differ for k.a", "expected 10 panels"):
            if need == "p1: plate": need = "p1: plate (64, 100, 336, 100) overlaps an area"
            assert need in text, "self-test expected issue: " + need + "\n" + text
        assert any("p2/en p2.a: no plate" in u for u in unv), unv
        assert any("laid out by older code" in u for u in unv), unv
        assert not any(i.startswith("p2") for i in issues), "an external plate-less panel is unverified, not failed"
    # the real catalogue, as shipped, must parse to 10 panels
    panels, keep = parse_catalogue(base)
    assert len(panels) == 10 and len(keep) >= 4, (len(panels), len(keep))
    return True


def main(argv):
    try: sys.stdout.reconfigure(encoding="utf-8")
    except Exception: pass
    if "--self-test" in argv: self_test(); print("check_station_hud self-test ok (font, contrast, fit, plate, overlap, keep-out, placeholder, panel-count violations all caught; plate-less panel reported unverified)"); return 0
    args = [a for a in argv if not a.startswith("--")]
    return report(pathlib.Path(args[0]) if args else HERE.parents[1])


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
