#!/usr/bin/env python3
"""F07 (first half) legibility script: smallest UI font size at 1280x800 (stdlib only, read-only).

What it does, statically, on Game/Assets/Scripts (Tests and Editor folders excluded):
  1. reads UiTokens.FontSizes (UI/UiFramework.cs) and the CanvasScaler reference resolution (DriverHudView.Reference);
  2. finds the text helper methods (a method with an int parameter named font / fontSize / size that builds a UI Text,
     for example UiStyle.Label, ShiftHud.Line, DriverHudView.Add) and evaluates the font-size argument of every call:
     integer literals, `f[N]` / `UiTokens.FontSizes[N]` token lookups and `const int` names in the same file;
  3. evaluates every direct `fontSize = <expr>` assignment the same way, and every `resizeTextMinSize` floor;
  4. converts to pixels at 1280x800: a CanvasScaler with ScaleWithScreenSize and the reference resolution equal to
     1280x800 has scale 1, so UI font px == fontSize. If the reference resolution changes the script scales by
     2^(0.5*log2(1280/refW) + 0.5*log2(800/refH)) (matchWidthOrHeight 0.5 as in every canvas today).
  5. prints every size below MIN_PX (9) as an OFFENDER and exits 1.

What it can NOT do (reported, never hidden):
  - sizes it cannot evaluate statically (computed expressions) are listed as UNRESOLVED;
  - world-space text (TextMesh fontSize/characterSize) has no pixel size without a camera; it is listed as WORLD-TEXT
    and needs the on-device legibility check (Deck H-6). This script therefore covers the screen-space half only.
  - runtime font fallback for cs/ru/zh-Hans glyphs and best-fit shrinking: only the configured minimum is read.
Usage: check_font_sizes.py [--self-test] [root]
"""
import math, pathlib, re, sys, tempfile

MIN_PX = 9.0
TARGET = (1280.0, 800.0)
PARAM_NAMES = ("font", "fontSize", "size")


def read(p): return p.read_text(encoding="utf-8-sig", errors="replace")


def strip_comments(text):
    """Blank out // and /* */ comments and string contents' newlines are kept so offsets/lines stay valid."""
    out = []; i = 0; n = len(text)
    while i < n:
        c = text[i]
        if text.startswith("//", i):
            j = text.find("\n", i); j = n if j < 0 else j
            out.append(" " * (j - i)); i = j
        elif text.startswith("/*", i):
            j = text.find("*/", i + 2); j = n if j < 0 else j + 2
            out.append("".join(ch if ch == "\n" else " " for ch in text[i:j])); i = j
        elif c == '"':
            j = i + 1
            while j < n and text[j] != '"':
                j += 2 if text[j] == "\\" else 1
            out.append(text[i:j + 1]); i = j + 1
        else:
            out.append(c); i += 1
    return "".join(out)


def split_args(s):
    args = []; depth = 0; cur = []; in_str = False; i = 0
    while i < len(s):
        c = s[i]
        if in_str:
            cur.append(c)
            if c == "\\": cur.append(s[i + 1] if i + 1 < len(s) else ""); i += 1
            elif c == '"': in_str = False
        elif c == '"': in_str = True; cur.append(c)
        elif c in "([{<" and not (c == "<" and not re.match(r"[A-Za-z]", s[i + 1:i + 2])): depth += 1; cur.append(c)
        elif c in ")]}>" and not (c == ">" and depth == 0): depth -= 1; cur.append(c)
        elif c == "," and depth == 0: args.append("".join(cur).strip()); cur = []
        else: cur.append(c)
        i += 1
    if "".join(cur).strip() or args: args.append("".join(cur).strip())
    return args


def match_paren(text, open_idx):
    depth = 0; i = open_idx; in_str = False
    while i < len(text):
        c = text[i]
        if in_str:
            if c == "\\": i += 1
            elif c == '"': in_str = False
        elif c == '"': in_str = True
        elif c == "(": depth += 1
        elif c == ")":
            depth -= 1
            if depth == 0: return i
        i += 1
    return -1


def line_of(text, idx): return text.count("\n", 0, idx) + 1


def scale_for(ref):
    return 2 ** (0.5 * math.log2(TARGET[0] / ref[0]) + 0.5 * math.log2(TARGET[1] / ref[1]))


class Ctx:
    def __init__(self, tokens, consts): self.tokens = tokens; self.consts = consts

    def evaluate(self, expr):
        e = expr.strip()
        e = re.sub(r"^\(int\)\s*", "", e)
        if re.fullmatch(r"\d+", e): return int(e)
        m = re.fullmatch(r"(?:f|UiTokens\.FontSizes|FontSizes)\[(\d+)\]", e)
        if m:
            i = int(m.group(1)); return self.tokens[i] if self.tokens and i < len(self.tokens) else None
        if e in self.consts: return self.consts[e]
        # F07/J15: a token looked up by a runtime index is bounded by the smallest token (worst case)
        if self.tokens and re.fullmatch(r"(?:f|UiTokens\.FontSizes|FontSizes)\[[A-Za-z_][\w.]*\]", e): return min(self.tokens)
        # a ternary is bounded by its smaller branch
        m = re.fullmatch(r"[^?]+\?\s*(\d+)\s*:\s*(\d+)", e)
        if m: return min(int(m.group(1)), int(m.group(2)))
        m = re.fullmatch(r"Mathf\.Max\(\s*(\d+)\s*,", e)
        return None


def load_tokens(root):
    p = root / "Game/Assets/Scripts/UI/UiFramework.cs"
    if not p.exists(): return None
    m = re.search(r"FontSizes\s*=\s*\{([^}]*)\}", read(p))
    return [int(x) for x in re.findall(r"\d+", m.group(1))] if m else None


def load_reference(root):
    p = root / "Game/Assets/Scripts/Stations/DriverHudView.cs"
    if p.exists():
        m = re.search(r"Reference\s*=\s*new Vector2\(\s*([\d.]+)f?\s*,\s*([\d.]+)f?\s*\)", read(p))
        if m: return (float(m.group(1)), float(m.group(2)))
    return None


SIG_RX = re.compile(r"(?:(?:public|private|internal|protected|static)\s+)*([A-Za-z_<>\[\]]+)\s+([A-Za-z_]\w*)\s*\(([^()]*)\)\s*(?:\{|=>)")


def find_helpers(text):
    """name -> param index of the font-size int, for methods that build or forward a UI Text."""
    helpers = {}
    for m in SIG_RX.finditer(text):
        ret, name, params = m.group(1), m.group(2), m.group(3)
        if name in ("if", "for", "while", "switch", "foreach", "lock", "using"): continue
        ps = split_args(params)
        for idx, p in enumerate(ps):
            pm = re.fullmatch(r"int\s+(\w+)(?:\s*=\s*\d+)?", p.strip())
            if not pm or pm.group(1) not in PARAM_NAMES: continue
            body = text[m.end():m.end() + 1500]
            if re.search(r"\bfontSize\s*=\s*" + pm.group(1) + r"\b", body[:1200]) or (ret == "Text" and re.search(r"\bfontSize\s*=|=>\s*\w+\.\w+\(", body[:1200])):
                helpers[name] = idx
    return helpers


def scan(root):
    """Returns dict with offenders, ok (list), unresolved, world, mins, tokens, scale."""
    tokens = load_tokens(root); ref = load_reference(root) or TARGET; scale = scale_for(ref)
    res = {"offenders": [], "ok": [], "unresolved": [], "world": [], "tokens": tokens, "ref": ref, "scale": scale, "files": 0}
    base = root / "Game/Assets/Scripts"
    files = []
    for f in sorted(base.rglob("*.cs")):
        posix = f.as_posix()
        if "/Tests/" in posix or "/Editor/" in posix: continue
        files.append((f, strip_comments(read(f))))
    res["files"] = len(files)
    local = {f: find_helpers(t) for f, t in files}              # unqualified calls: same file only (names like Add/Line collide)
    public = {}                                                 # Class.Name(...) calls: class = file stem
    for f, t in files:
        for name, idx in local[f].items(): public[(f.stem, name)] = idx
    rel = lambda f: f.relative_to(root).as_posix()

    def record(f, t, idx, expr, what):
        ctx = Ctx(tokens, {k: int(v) for k, v in re.findall(r"const\s+int\s+(\w+)\s*=\s*(\d+)\s*;", t)})
        v = ctx.evaluate(expr)
        where = f"{rel(f)}:{line_of(t, idx)}"
        if v is None: res["unresolved"].append(f"{where} {what} = {expr}")
        else:
            px = v * scale
            (res["offenders"] if px < MIN_PX else res["ok"]).append(f"{where} {what} = {expr} -> {px:g} px")

    if tokens:
        for i, s in enumerate(tokens):
            px = s * scale
            if px < MIN_PX: res["offenders"].append(f"UI/UiFramework.cs UiTokens.FontSizes[{i}] = {s} -> {px:g} px")
    else: res["unresolved"].append("UiTokens.FontSizes not found")

    for f, t in files:
        # direct assignments
        for m in re.finditer(r"\bfontSize\s*=\s*([^;]+);", t):
            line_start = t.rfind("\n", 0, m.start()) + 1; line_end = t.find("\n", m.end()); line = t[line_start:line_end if line_end > 0 else None]
            expr = m.group(1).strip()
            if "characterSize" in line or "TextMesh" in line or re.search(r"\b(tag|textMesh)\b", line[:m.start() - line_start]):
                res["world"].append(f"{rel(f)}:{line_of(t, m.start())} TextMesh fontSize = {expr} (world space)"); continue
            if re.fullmatch(r"(?:font|size|fontSize)", expr): continue          # helper body: its callers are evaluated instead
            record(f, t, m.start(), expr, "fontSize")
        for m in re.finditer(r"\bresizeTextMinSize\s*=\s*([^;]+);", t):
            mm = re.match(r"Mathf\.Max\(\s*(\d+)\s*,", m.group(1).strip())
            floor = int(mm.group(1)) if mm else Ctx(tokens, {}).evaluate(m.group(1))
            where = f"{rel(f)}:{line_of(t, m.start())}"
            if floor is None: res["unresolved"].append(f"{where} resizeTextMinSize = {m.group(1).strip()}")
            elif floor * scale < MIN_PX: res["offenders"].append(f"{where} resizeTextMinSize floor {floor} -> {floor * scale:g} px")
            else: res["ok"].append(f"{where} resizeTextMinSize floor {floor} -> {floor * scale:g} px")
        # helper call sites
        sites = [(n, i, r"(?<![\w.])") for n, i in local[f].items()] + [(n, i, re.escape(c) + r"\.") for (c, n), i in public.items() if c != f.stem]
        for name, idx, prefix in sites:
            for m in re.finditer(prefix + re.escape(name) + r"\s*\(", t):
                head = t[max(0, m.start() - 40):m.start()]
                if re.search(r"(?:\bText|\bvoid|\bstatic|\bint|\bstring)\s+$", head): continue      # the declaration itself
                op = t.index("(", m.start()); cl = match_paren(t, op)
                if cl < 0: continue
                args = split_args(t[op + 1:cl])
                if idx < len(args):
                    if not re.fullmatch(r"(?:font|size|fontSize)", args[idx]): record(f, t, m.start(), args[idx], name + "()")
    return res


def report(res):
    for k, title in (("offenders", "OFFENDER (below %g px)" % MIN_PX), ("unresolved", "UNRESOLVED (not evaluated statically)"), ("world", "WORLD-TEXT (not pixel-checkable here)")):
        for x in res[k]: print(f"{title}: {x}")
    sizes = sorted({float(re.search(r"-> ([\d.]+) px", x).group(1)) for x in res["ok"] + res["offenders"] if "-> " in x})
    print(f"check_font_sizes: {len(res['ok']) + len(res['offenders'])} UI size sites evaluated in {res['files']} files, scale {res['scale']:g} "
          f"(reference {res['ref'][0]:g}x{res['ref'][1]:g}); smallest evaluated {sizes[0] if sizes else 'n/a'} px; "
          f"{len(res['offenders'])} offenders, {len(res['unresolved'])} unresolved, {len(res['world'])} world-text sites")
    print("check_font_sizes: covers screen-space (canvas) text only; world-space TextMesh text and per-language fallback glyphs need the Deck H-6 check")
    return 1 if res["offenders"] else 0


def self_test():
    with tempfile.TemporaryDirectory() as t:
        root = pathlib.Path(t)
        def w(rel, text):
            p = root / rel; p.parent.mkdir(parents=True, exist_ok=True); p.write_text(text, encoding="utf-8")
        w("Game/Assets/Scripts/UI/UiFramework.cs", "class UiTokens { public static readonly int[] FontSizes = { 8, 14, 16 }; }\n")
        w("Game/Assets/Scripts/Stations/DriverHudView.cs", "class D { public static readonly Vector2 Reference = new Vector2(1280f, 800f); }\n")
        w("Game/Assets/Scripts/Game/Ui.cs", """class Ui {
  const int Tiny = 7;
  public static Text Label(RectTransform p, Vector2 at, Vector2 sz, int font, uint c) { var t = go.AddComponent<Text>(); t.fontSize = font; t.resizeTextMinSize = Mathf.Max(12, font - 6); return t; }
  void Build(int[] f) {
    Label(p, a, b, 14, 0);                       // fine
    Label(p, a,
          b, 8, 0);                              // offender, multi-line call
    Label(p, a, b, f[0], 0);                     // token 8 offender
    Label(p, a, b, Tiny, 0);                     // const offender
    Label(p, a, b, Compute(), 0);                // unresolved
    // Label(p, a, b, 3, 0);                     // commented out: ignored
    tag.fontSize = 6; tag.characterSize = 0.05f; // world text, not a UI offender
    other.fontSize = 5;                          // direct assignment offender
  }
}
""")
        w("Game/Assets/Scripts/Game/Tests/T.cs", "class T { void F() { Label(p, a, b, 2, 0); } }\n")
        r = scan(root)
        off = "\n".join(r["offenders"])
        for need in ("UiTokens.FontSizes[0] = 8", "Ui.cs:6 Label() = 8", "Ui.cs:8 Label() = f[0]", "Ui.cs:9 Label() = Tiny", "Ui.cs:13 fontSize = 5"):
            assert need in off, "self-test expected offender: " + need + "\n" + off
        assert len(r["offenders"]) == 5, "self-test offender count\n" + off
        assert any("Compute()" in x for x in r["unresolved"]), "self-test expected unresolved Compute()"
        assert len(r["world"]) == 1 and "Ui.cs:12" in r["world"][0], "self-test expected one world-text site " + str(r["world"])
        assert not any("Tests" in x for x in r["offenders"] + r["ok"]), "Tests folder must be skipped"
        assert any("Label() = 14" in x for x in r["ok"]), "14 px site should be ok"
        # scale: a 1920x1200 reference halves nothing but shrinks 12 to 8: scale(1920x1200)=0.667
        w("Game/Assets/Scripts/Stations/DriverHudView.cs", "class D { public static readonly Vector2 Reference = new Vector2(1920f, 1200f); }\n")
        r2 = scan(root)
        assert any("Label() = 14 -> 9.33" in x for x in r2["ok"]), "scale must follow the reference resolution: " + str(r2["ok"])
        assert any("Label() = 14" in x for x in r2["ok"]) and len(r2["offenders"]) >= 5
        assert report.__name__
    return True


def main(argv):
    if "--self-test" in argv: self_test(); print("check_font_sizes self-test ok (5 planted offenders, 1 unresolved, 1 world-text, comments/tests skipped, scale follows reference)"); return 0
    args = [a for a in argv if not a.startswith("--")]
    root = pathlib.Path(args[0]) if args else pathlib.Path(__file__).resolve().parents[2]
    return report(scan(root))


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
