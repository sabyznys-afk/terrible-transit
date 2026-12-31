"""Snapshot every worktree of a repository into a recovery folder, and verify it.

  python handoff.py snapshot --repo <dir> --backup <dir> [--extra-repo <dir>] [--extra-dir <dir>]
  python handoff.py verify --backup <dir>

Nothing in any worktree is changed. Copies modified and untracked files byte for byte, writes a binary patch per
worktree, a Git bundle of every commit origin does not have, the LFS objects behind those commits, and
RECOVERY_MANIFEST.json with a SHA-256 for every file. The home directory is written as %USERPROFILE%.
"""
import argparse, datetime, hashlib, json, os, pathlib, re, shutil, subprocess, sys

SKIP_DIRS = {"library", "temp", "obj", "bin", "logs", "build", "builds", ".typecheck", ".shots", ".tmp",
             "__pycache__", "node_modules", ".vs", "usersettings"}
SKIP_EXT = {".log", ".data", ".raw", ".pdb"}
SECRET = re.compile(r"(^|[\\/])(\.env[^\\/]*|[^\\/]*\.(pem|key|pfx|p12)|[^\\/]*(credential|secret|cookie)[^\\/]*|[^\\/]*token[^\\/]*\.(txt|json|ya?ml|ini))$", re.I)
MAX_BYTES = 300 * 1024 * 1024
HOME = str(pathlib.Path.home())
ENV = dict(os.environ, GIT_OPTIONAL_LOCKS="0", GIT_TERMINAL_PROMPT="0", GCM_INTERACTIVE="never")


def git(cwd, *args, binary=False, timeout=1800):
    p = subprocess.run(["git", "-C", str(cwd), "-c", "core.quotepath=false", *args], capture_output=True, env=ENV, timeout=timeout)
    return (p.returncode, p.stdout if binary else p.stdout.decode("utf-8", "replace"), p.stderr.decode("utf-8", "replace"))


def clean(path):
    return str(path).replace(HOME, "%USERPROFILE%").replace(HOME.replace("\\", "/"), "%USERPROFILE%")


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def tree_name(path, used):
    name = re.sub(r"[^A-Za-z0-9._-]+", "-", "-".join(pathlib.PurePath(path).parts[-2:])).strip("-")
    while name in used:
        name += "x"
    used.add(name)
    return name


def worktrees(repo):
    out, current = [], {}
    for line in git(repo, "worktree", "list", "--porcelain")[1].splitlines() + [""]:
        if not line:
            if current:
                out.append(current)
            current = {}
            continue
        key, _, value = line.partition(" ")
        current[key] = value or True
    return out


def add(backup, files, target):
    files.append({"path": target.relative_to(backup).as_posix(), "sha256": sha(target), "bytes": target.stat().st_size})
    return files[-1]


def copy(source, target, backup, files):
    target.parent.mkdir(parents=True, exist_ok=True)
    # a resumed snapshot keeps what it already has
    if not (target.is_file() and target.stat().st_size == source.stat().st_size and target.stat().st_mtime >= source.stat().st_mtime):
        shutil.copyfile(source, target)
    return add(backup, files, target)


def snapshot_tree(path, name, backup, files):
    entry = {"path": clean(path), "name": name, "changes": [], "skipped": 0, "deleted": 0}
    if not pathlib.Path(path).is_dir():
        entry["error"] = "folder is missing"
        return entry
    code, head, _ = git(path, "rev-parse", "HEAD")
    entry["head"] = head.strip() if code == 0 else None
    entry["branch"] = git(path, "branch", "--show-current")[1].strip() or "(detached)"
    if git(path, "ls-files")[1].strip() == "":
        entry["note"] = "checkout never finished (empty index): holds only checked-out copies of HEAD, nothing copied"
        return entry
    try:
        code, raw, err = git(path, "status", "--porcelain=v1", "-z", "--untracked-files=all", "--no-renames")
    except subprocess.TimeoutExpired:
        entry["error"] = "git status timed out"
        return entry
    if code:
        entry["error"] = "git status failed: " + clean(err.strip()[:200])
        return entry
    changed = []
    for item in filter(None, raw.split("\0")):
        state, rel = item[:2], item[3:]
        pure = pathlib.PurePosixPath(rel)
        if state == "??" and (SKIP_DIRS & {p.lower() for p in pure.parts[:-1]} or pure.suffix.lower() in SKIP_EXT):
            entry["skipped"] += 1
            continue
        source = pathlib.Path(path) / rel
        if not source.is_file():
            entry["deleted"] += 1       # a partial checkout shows thousands of these; the content is in Git
            continue
        record = {"file": rel, "state": state.strip()}
        entry["changes"].append(record)
        if state != "??":
            changed.append(rel)
        if SECRET.search(rel):
            record["note"] = "not copied: looks like a secret"
        elif source.stat().st_size > MAX_BYTES:
            record["note"] = "not copied: over 300 MB"
        else:
            with open(source, "rb") as f:
                if f.read(42).startswith(b"version https://git-lfs.github.com/spec"):
                    record["note"] = "LFS pointer only"
            done = copy(source, backup / "worktrees" / name / rel, backup, files)
            record.update(backup=done["path"], sha256=done["sha256"], bytes=done["bytes"])
    if changed:
        code, patch, _ = git(path, "diff", "--binary", "--diff-filter=AMT", "HEAD", binary=True)
        if code == 0 and patch:
            target = backup / "patches" / (name + ".patch")
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(patch)
            entry["patch"] = add(backup, files, target)["path"]
    return entry


def make_bundle(repo, target, backup, files):
    code, _, err = git(repo, "bundle", "create", str(target), "--branches", "--not", "--remotes=origin", timeout=3600)
    if code:
        return {"note": "nothing to bundle" if "empty bundle" in err else clean(err.strip()[:300])}
    ok = git(repo, "bundle", "verify", str(target))[0] == 0
    add(backup, files, target)
    return {"path": target.name, "verified": ok, "heads": git(repo, "bundle", "list-heads", str(target))[1].splitlines()}


def snapshot(args):
    repo, backup = pathlib.Path(args.repo), pathlib.Path(args.backup)
    backup.mkdir(parents=True, exist_ok=True)
    files, trees, used = [], [], set()
    listed = [(w["worktree"], w) for w in worktrees(repo)] + [(e, None) for e in args.extra_repo]
    for path, info in listed:
        name = tree_name(path, used)
        entry = snapshot_tree(path, name, backup, files)
        entry["separate_repository"] = info is None
        entry["locked"] = bool(info) and "locked" in info
        if entry.get("head"):
            entry["commits_not_on_origin"] = int(git(path, "rev-list", "--count", "HEAD", "--not", "--remotes=origin")[1].strip() or 0)
            if info is None:
                entry["bundle"] = make_bundle(path, backup / (name + ".bundle"), backup, files)
        trees.append(entry)
        print(f"{name}: {len(entry['changes'])} changed, {entry['deleted']} absent, {entry.get('commits_not_on_origin', '?')} unpushed {entry.get('error', '')}", flush=True)

    extra = []
    for folder in args.extra_dir:
        root, name = pathlib.Path(folder), tree_name(folder, used)
        count = 0
        for current, dirs, names in os.walk(root):
            dirs[:] = [d for d in dirs if d.lower() not in SKIP_DIRS]
            for n in names:
                source = pathlib.Path(current) / n
                if not SECRET.search(str(source)) and source.stat().st_size <= MAX_BYTES:
                    copy(source, backup / "extra" / name / source.relative_to(root), backup, files)
                    count += 1
        extra.append({"original": clean(root), "backup": "extra/" + name, "files": count})
        print(f"{name}: {count} files", flush=True)

    manifest = {"created": datetime.datetime.now().isoformat(timespec="seconds"),
                "repository": git(repo, "remote", "get-url", "origin")[1].strip(), "worktrees": trees, "extra_folders": extra}
    refs = git(repo, "for-each-ref", "--format=%(refname) %(objectname)", "refs/heads", "refs/remotes")[1]
    manifest["refs"] = dict(line.split(" ") for line in refs.splitlines())
    manifest["bundle"] = make_bundle(repo, backup / "unpushed.bundle", backup, files)

    # LFS content behind the commits origin does not have
    common = pathlib.Path(git(repo, "rev-parse", "--path-format=absolute", "--git-common-dir")[1].strip())
    listing = git(repo, "log", "--branches", "--not", "--remotes=origin", "-p", "--no-ext-diff", "--no-textconv", "-G", "^oid sha256:", "--format=")[1]
    oids = sorted(set(re.findall(r"^\+oid sha256:([0-9a-f]{64})", listing, re.M)))
    have, missing = 0, []
    for oid in oids:
        source = common / "lfs" / "objects" / oid[:2] / oid[2:4] / oid
        if source.is_file():
            copy(source, backup / "lfs-objects" / oid, backup, files)
            have += 1
        else:
            missing.append(oid)
    manifest["lfs_unpushed"] = {"copied": have, "missing": missing}
    manifest["files"] = files
    (backup / "RECOVERY_MANIFEST.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8")
    print(f"snapshot: {len(trees)} trees, {len(files)} files, {sum(f['bytes'] for f in files) / 1e6:.0f} MB, "
          f"bundle {manifest['bundle']}"[:600])
    print(f"LFS: {have} copied, {len(missing)} missing")
    return 0


def verify(args):
    backup = pathlib.Path(args.backup)
    manifest = json.loads((backup / "RECOVERY_MANIFEST.json").read_text(encoding="utf-8"))
    bad = [f["path"] for f in manifest["files"] if not (backup / f["path"]).is_file() or sha(backup / f["path"]) != f["sha256"]]
    print(f"verify: {len(manifest['files'])} files, {len(bad)} bad")
    for path in bad[:20]:
        print("  BAD", path)
    return 1 if bad else 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["snapshot", "verify"])
    parser.add_argument("--repo")
    parser.add_argument("--backup", required=True)
    parser.add_argument("--extra-repo", action="append", default=[])
    parser.add_argument("--extra-dir", action="append", default=[])
    a = parser.parse_args()
    sys.exit(snapshot(a) if a.command == "snapshot" else verify(a))
