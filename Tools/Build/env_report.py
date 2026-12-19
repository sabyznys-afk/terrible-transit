#!/usr/bin/env python3
"""
T005: run Tools/Build/verify_env.ps1 (reads only; does not start Unity) and write its output, with personal data removed,
to Reports/t005_verify_env.md. --unity-exe sets UNITY_EXE for this run only; nothing on the machine is changed.
Exit code = the script's (number of failed checks).
"""
import argparse
import datetime
import getpass
import os
import pathlib
import platform
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]


def scrub(text, names):
    text = re.sub(r"[\w.+-]+@[\w-]+\.[\w.-]+", "<email>", text)
    text = re.sub(r"(?i)([A-Z]:[\\/]Users[\\/]|/home/)[^\\/\r\n\"'\]]+", r"\1<user>", text)
    for name in names:
        if name and len(name) > 2:
            text = re.sub(re.escape(name), "<redacted>", text, flags=re.IGNORECASE)
    return text


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--unity-exe")
    ap.add_argument("--out", default=str(ROOT / "Reports/t005_verify_env.md"))
    a = ap.parse_args()
    env = dict(os.environ)
    preset = bool(env.get("UNITY_EXE"))
    if a.unity_exe:
        env["UNITY_EXE"] = a.unity_exe
    p = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(ROOT / "Tools/Build/verify_env.ps1")],
                       capture_output=True, text=True, errors="replace", env=env)
    output = scrub((p.stdout + p.stderr).strip(), [getpass.getuser(), platform.node()])
    source = "passed to env_report.py for this run only" if a.unity_exe else "taken from the environment" if preset else "not set"
    lines = ["# T005 environment check", "",
             f"Date: {datetime.date.today().isoformat()}. Script: `Tools/Build/verify_env.ps1`, exit code {p.returncode} (number of failed checks).",
             f"UNITY_EXE: {source}. UNITY_EXE already set in the calling environment: {'yes' if preset else 'no'}.", "",
             "```", output, "```", "",
             "Not covered by this script: gh, a registered self-hosted runner, a Unity batchmode compile, the worktree farm and backups.", ""]
    pathlib.Path(a.out).write_text("\n".join(lines), encoding="utf-8")
    print(output)
    print(f"exit {p.returncode}; written {a.out}")
    return p.returncode


if __name__ == "__main__":
    sys.exit(main())
