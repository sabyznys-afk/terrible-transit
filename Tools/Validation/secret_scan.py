#!/usr/bin/env python3
"""Minimal secret scan of tracked files (patterns only; not a substitute for GitHub secret scanning)."""
import re, subprocess, sys
PAT = [r"ghp_[A-Za-z0-9]{30,}", r"github_pat_[A-Za-z0-9_]{30,}", r"AKIA[0-9A-Z]{16}", r"sk-[A-Za-z0-9]{32,}", r"-----BEGIN (RSA |EC )?PRIVATE KEY-----", r"(?i)(password|passwd|api[_-]?key|secret)\s*[:=]\s*['\"][^'\"]{8,}['\"]"]
try: files = subprocess.check_output(["git", "ls-files"], text=True).split()
except Exception: import pathlib; files = [str(p) for p in pathlib.Path(".").rglob("*") if p.is_file() and ".git" not in p.parts]
hits = []
for f in files:
    try: t = open(f, errors="ignore").read()
    except OSError: continue
    for p in PAT:
        if re.search(p, t) and not f.endswith("secret_scan.py"): hits.append((f, p))
print("no secrets found" if not hits else "\n".join(f"{f}: {p}" for f, p in hits)); sys.exit(1 if hits else 0)
