# T005 environment check

Date: 2026-12-19. Script: `Tools/Build/verify_env.ps1`, exit code 0 (number of failed checks).
UNITY_EXE: passed to env_report.py for this run only. UNITY_EXE already set in the calling environment: no.

```
OK   git : git version 2.55.0.windows.5
OK   lfs : git-lfs/3.7.1 (GitHub; windows amd64; go 1.25.1; git b84b3384)
OK   dotnet : 9.0.312 [C:\Program Files\dotnet\sdk]
OK   python : Python 3.14.6
OK   UNITY_EXE C:/Program Files/Unity/Hub/Editor/6000.4.0f1/Editor/Unity.exe
```

Not covered by this script: gh, a registered self-hosted runner, a Unity batchmode compile, the worktree farm and backups.
