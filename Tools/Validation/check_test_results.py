#!/usr/bin/env python3
"""J01: a Unity test run counts only when its results file exists, ran at least one test that passed and none that failed.

  python Tools/Validation/check_test_results.py results.xml [--self-test]

Unity can exit 0 without having run anything; run_unity.ps1 calls this after every editmode and playmode run."""
import contextlib
import io
import pathlib
import sys
import tempfile
import xml.etree.ElementTree as ET


def verdict(path):
    """(ok, message) for an NUnit 3 results file as Unity's -testResults writes it."""
    try:
        root = ET.parse(path).getroot()
    except (OSError, ET.ParseError) as e:
        return False, f"no readable test results: {e}"
    if root.tag != "test-run":
        return False, f"{path}: root element is <{root.tag}>, expected <test-run>"
    try:
        total, passed, failed = (int(root.get(k)) for k in ("total", "passed", "failed"))
    except (TypeError, ValueError):
        return False, f"{path}: total/passed/failed counts are missing"
    result = root.get("result", "")
    counts = f"total={total} passed={passed} failed={failed} result={result}"
    if total < 1 or passed < 1:
        return False, f"no test ran and passed ({counts})"
    if failed or result.startswith("Failed"):
        return False, f"tests failed ({counts})"
    return True, counts


def self_test():
    fails = []
    run = '<test-run result="{}" total="{}" passed="{}" failed="{}"/>'
    cases = [("passed", run.format("Passed", 3, 3, 0), True), ("some skipped", run.format("Passed", 3, 2, 0), True),
             ("zero tests", run.format("Passed", 0, 0, 0), False), ("all skipped", run.format("Skipped", 3, 0, 0), False),
             ("a failure", run.format("Failed(Child)", 3, 2, 1), False), ("failed run, no failed count", run.format("Failed", 3, 3, 0), False),
             ("no counts", '<test-run result="Passed"/>', False), ("wrong root", "<testsuite/>", False),
             ("cut off", "<test-run total=", False), ("empty file", "", False), ("missing file", None, False)]
    with tempfile.TemporaryDirectory() as d:
        for i, (name, text, want) in enumerate(cases):
            path = pathlib.Path(d, f"{i}.xml")
            if text is not None:
                path.write_text(text, encoding="utf-8")
            with contextlib.redirect_stdout(io.StringIO()):
                got = main([str(path)])
            if got != (0 if want else 1):
                fails.append(f"{name}: exit {got}")
    if fails:
        print("check_test_results self-test FAILED:\n  " + "\n  ".join(fails))
        return 1
    print(f"check_test_results self-test ok ({len(cases)} cases)")
    return 0


def main(argv):
    if "--self-test" in argv:
        return self_test()
    if len(argv) != 1:
        print(__doc__)
        return 2
    ok, message = verdict(argv[0])
    print(("test results ok: " if ok else "test results FAIL: ") + message)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
