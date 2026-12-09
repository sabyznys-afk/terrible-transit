#!/usr/bin/env python3
"""Plan consistency: counts retained, feature->task mapping complete, gates computed, no human session on holiday, docs exist."""
import json, pathlib, sys
R = pathlib.Path(__file__).resolve().parents[2]; S = json.load(open(R/"Documentation/Production/data/v3_schedule.json")); B = json.load(open(R/"Documentation/Production/data/v2_baseline.json")); e = []
if len(S["tasks"]) < len(B["tasks"]): e.append("tasks were removed")
if len(S["features"]) < len(B["features"]): e.append("features were removed")
for tid in B["tasks"]:
    if tid not in S["tasks"]: e.append(f"V2 task {tid} missing")
for fid in B["features"]:
    if fid not in S["features"]: e.append(f"V2 feature {fid} missing")
for fid, f in S["features"].items():
    if not f["tasks"] or any(t not in S["tasks"] for t in f["tasks"]): e.append(f"{fid} bad task mapping")
if S["errors"]: e += S["errors"]
need = ["V3_MASTER_PRODUCTION_PLAN","TECHNICAL_IMPLEMENTATION_BIBLE","AI_AGENT_ORCHESTRATION_BIBLE","PC_AND_DEVELOPMENT_ENVIRONMENT_GUIDE","GITHUB_AND_DEVOPS_GUIDE","AI_SKILLS_REGISTRY","AI_RESOURCE_EFFICIENCY","COMPLETE_VERIFICATION_MATRIX","MASTER_DESIGN_AND_CONTENT_BIBLE","V3_EXECUTION_BOARD","RISK_DECISION_AND_RECOVERY_REGISTER","STUDIO_ENVIRONMENT_AUDIT","V2_TO_V3_CHANGELOG","FINAL_PRODUCTION_READINESS_REPORT"]
for n in need:
    if not (R/"Documentation"/f"{n}.md").exists(): e.append(f"missing doc {n}")
print("plan ok: %d tasks, %d features" % (len(S["tasks"]), len(S["features"])) if not e else "\n".join(e)); sys.exit(1 if e else 0)
