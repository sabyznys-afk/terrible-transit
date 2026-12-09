#!/usr/bin/env python3
"""L01 no-hardcoded-UI-text lint. Fails if C# under the UI folders sets visible text from a string literal.
Allowed: string-table keys via ILocalization.T(...), or a line ending in  // lint:allow-text  (needs a reason).
Usage: check_hardcoded_text.py [--self-test] [root]"""
import pathlib, re, sys, tempfile
UI_DIRS = ["Game/Assets/Scripts/UI", "Game/Assets/UI"]
PATTERNS = [re.compile(p) for p in (
    r'\.(text|title|label|tooltip|description)\s*=\s*\$?@?"',
    r'\bnew\s+(Label|Button|Toggle|TextField|Foldout|Tab)\s*\(\s*\$?@?"',
    r'\b(SetText|SetLabel|SetTitle|SetTooltip)\s*\(\s*\$?@?"',
)]
def scan(root):
    bad = []
    for d in UI_DIRS:
        for f in sorted((root / d).rglob("*.cs")) if (root / d).exists() else []:
            if "/Tests/" in f.as_posix() or "/Editor/" in f.as_posix(): continue
            for n, line in enumerate(f.read_text(encoding="utf-8-sig", errors="replace").splitlines(), 1):
                code = line.split("//")[0] if "lint:allow-text" not in line else ""
                if "lint:allow-text" in line: continue
                if any(p.search(code) for p in PATTERNS): bad.append(f"{f.relative_to(root).as_posix()}:{n}: hardcoded UI text: {line.strip()[:100]}")
    return bad
def self_test():
    with tempfile.TemporaryDirectory() as t:
        root = pathlib.Path(t); ui = root / "Game/Assets/Scripts/UI"; ui.mkdir(parents=True)
        (ui / "Bad.cs").write_text('class B {\n void F(){\n label.text = "Play";\n var b = new Button("OK");\n SetText("Hi");\n } }\n')
        (ui / "Good.cs").write_text('class G { void F(){ label.text = loc.T("menu.play"); x = "ok"; // lint:allow-text\n label.text = "Debug"; // lint:allow-text debug overlay\n } }\n')
        found = scan(root)
        assert len(found) == 3 and all("Bad.cs" in x for x in found), found
    return True
def main(a):
    if "--self-test" in a: self_test(); print("self-test ok (flags 3 violations, allows keys and marked lines)"); return 0
    root = pathlib.Path(a[0]) if a else pathlib.Path(__file__).resolve().parents[2]
    bad = scan(root)
    for b in bad: print(b)
    print("hardcoded-text lint:", "FAIL" if bad else "ok"); return 1 if bad else 0
if __name__ == "__main__": sys.exit(main(sys.argv[1:]))