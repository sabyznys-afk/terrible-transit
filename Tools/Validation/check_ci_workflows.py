#!/usr/bin/env python3
"""J01: regression lint for .github/workflows. Standard library only (no YAML package), no network.

  python Tools/Validation/check_ci_workflows.py [--dir DIR] [--self-test]

Fails when: a workflow triggered by pull_request*, or merge_group, has a job that is not on a GitHub-hosted runner; a workflow
does not limit its token to `contents: read`; an actions/checkout step keeps its credentials.
LIMIT: this guards our own edits. It does NOT stop a fork pull request, which brings its own workflow files (and could delete
this check). Only the repository settings do that: Documentation/Human/RUNNER_SETUP.md."""
import pathlib
import re
import sys
import tempfile

R = pathlib.Path(__file__).resolve().parents[2]
HOSTED = re.compile(r"^(ubuntu|windows|macos)-[\w.-]+$")
UNTRUSTED = re.compile(r"\b(pull_request\w*|merge_group)\b")


def lines_of(text):
    """(indent, content) without comments and blank lines. A '#' starts a comment at line start or after a space."""
    out = []
    for raw in text.splitlines():
        line = re.sub(r"(^|\s)#.*$", "", raw).rstrip()
        if line.strip():
            out.append((len(line) - len(line.lstrip()), line.strip()))
    return out


def blocks(lines):
    """Split lines at their smallest indent: {key: (inline value, child lines)}. A '- ' list at the key's own indent is a child."""
    out, key = {}, None
    if not lines:
        return out
    base = min(i for i, _ in lines)
    for indent, s in lines:
        m = re.match(r"""^["']?([\w.-]+)["']?\s*:(?:\s+(.*))?$""", s) if indent == base else None
        if m:
            key = m.group(1)
            out[key] = (m.group(2) or "", [])
        elif key:
            out[key][1].append((indent, s))
    return out


def runner_labels(inline, children):
    if inline:
        return [x.strip().strip("\"'") for x in inline.strip("[]").split(",") if x.strip()]
    return [s.lstrip("- ").strip().strip("\"'") for _, s in children]


def problems(name, text):
    lines = lines_of(text)
    top = blocks(lines)
    found = []
    on_inline, on_children = top.get("on", ("", []))
    untrusted = sorted(set(UNTRUSTED.findall(" ".join([on_inline] + [s for _, s in on_children]))))
    for job, (inline, children) in blocks(top.get("jobs", ("", []))[1]).items():
        body = blocks(children)
        labels = runner_labels(*body["runs-on"]) if "runs-on" in body else []
        # anything not clearly GitHub-hosted (expressions, custom labels, reusable workflows) counts as self-hosted
        if untrusted and not (labels and all(HOSTED.match(x) for x in labels)):
            found.append(f"{name}: job '{job}' may run on a self-hosted machine and the workflow takes {', '.join(untrusted)}")
        for n, (_, s) in enumerate(body.get("permissions", ("", []))[1]):
            if s.endswith("write"):
                found.append(f"{name}: job '{job}' grants write permission ({s})")
    perm_inline, perm_children = top.get("permissions", ("", []))
    perms = perm_inline.replace(" ", "") if perm_inline else ",".join(s.replace(" ", "") for _, s in perm_children)
    if perms.strip("{}") != "contents:read":
        found.append(f"{name}: top-level permissions must be exactly 'contents: read'")
    for n, (indent, s) in enumerate(lines):
        if not re.search(r"\buses\s*:\s*[\"']?actions/checkout@", s):
            continue
        # the step: from its '- ' line to the next line that is not indented deeper than that dash
        first = n
        while first > 0 and not lines[first][1].startswith("- "):
            first -= 1
        step = [lines[first][1]]
        for i, t in lines[first + 1:]:
            if i <= lines[first][0]:
                break
            step.append(t)
        if not re.search(r"\bpersist-credentials\s*:\s*false\b", " ".join(step)):
            found.append(f"{name}: actions/checkout step {s!r} must set persist-credentials: false")
    return found


def check(folder):
    files = sorted(p for p in pathlib.Path(folder).glob("*") if p.suffix in (".yml", ".yaml"))
    if not files:
        return [f"no workflow files in {folder}"]
    return [x for p in files for x in problems(p.name, p.read_text(encoding="utf-8"))]


GOOD = """on:
  push: { branches: [main] }   # pull_request only in this comment
permissions:
  contents: read
jobs:
  build:
    runs-on: [self-hosted, windows, unity]
    steps:
      - uses: actions/checkout@v4
        with: { lfs: true, persist-credentials: false }
"""
HOSTED_PR = """on: { pull_request: {}, merge_group: {} }
permissions: { contents: read }
jobs:
  a:
    runs-on: ubuntu-latest
    steps:
      - name: get
        uses: actions/checkout@v4
        with:
          persist-credentials: false
"""


def self_test():
    fails = []

    def expect(name, text, *words):
        got = problems(name, text)
        if len(got) != len(words) or any(w not in g for w, g in zip(words, got)):
            fails.append(f"{name}: got {got}, wanted {words}")

    expect("good self-hosted", GOOD)
    expect("good hosted pull request", HOSTED_PR)
    expect("block pull_request", GOOD.replace("on:\n", "on:\n  pull_request: { paths: ['Game/**'] }\n"), "self-hosted")
    expect("merge_group", GOOD.replace("on:\n", "on:\n  merge_group: {}\n"), "self-hosted")
    expect("pull_request_target", GOOD.replace("on:\n", "on:\n  pull_request_target:\n"), "self-hosted")
    expect("list trigger", GOOD.replace("on:\n  push: { branches: [main] }   # pull_request only in this comment\n", "on: [push, pull_request]\n"), "self-hosted")
    expect("list at key indent", GOOD.replace("on:\n  push: { branches: [main] }   # pull_request only in this comment\n", "on:\n- push\n- pull_request\n"), "self-hosted")
    expect("custom label without self-hosted", HOSTED_PR.replace("ubuntu-latest", "[windows, unity]"), "self-hosted")
    expect("runner from an expression", HOSTED_PR.replace("ubuntu-latest", "${{ matrix.os }}"), "self-hosted")
    expect("block runs-on list", HOSTED_PR.replace("runs-on: ubuntu-latest\n", "runs-on:\n      - self-hosted\n      - unity\n"), "self-hosted")
    expect("no permissions", GOOD.replace("permissions:\n  contents: read\n", ""), "permissions")
    expect("write permission", GOOD.replace("  contents: read\n", "  contents: write\n"), "permissions")
    expect("job write permission", GOOD.replace("    steps:\n", "    permissions:\n      contents: write\n    steps:\n"), "write permission")
    expect("credentials kept", GOOD.replace(", persist-credentials: false", ""), "persist-credentials")
    expect("credentials kept, next step sets it", GOOD.replace(", persist-credentials: false", "") + "      - uses: x/y@v1\n        with: { persist-credentials: false }\n", "persist-credentials")
    with tempfile.TemporaryDirectory() as d:
        if not check(d):
            fails.append("an empty workflow folder must fail")
    if fails:
        print("check_ci_workflows self-test FAILED:\n  " + "\n  ".join(fails))
        return 1
    print("check_ci_workflows self-test ok (16 cases)")
    return 0


def main(argv):
    if "--self-test" in argv:
        return self_test()
    folder = argv[argv.index("--dir") + 1] if "--dir" in argv else R / ".github/workflows"
    found = check(folder)
    for x in found:
        print("FAIL  " + x)
    print(f"ci workflows: {len(found)} problems")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
