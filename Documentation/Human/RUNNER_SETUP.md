# Registering the Unity runner safely (owner steps)

For the owner only: these need repository-admin rights and your PC. Nobody has run these steps or the workflow on a real
runner yet, so the points marked UNVERIFIED are expectations, not observations.

## Read this first: the workflow file does not protect your PC

A self-hosted runner runs whatever a workflow tells it to, on your machine. While the repository is **public**, anyone can fork
it, add their own workflow with `on: pull_request` and `runs-on: self-hosted`, and open a pull request. Our `unity.yml` not
listening to pull requests does not stop that, because the pull request brings its own files. By default GitHub only asks your
approval for first-time contributors, so someone with one merged pull request needs none.

**So: do not register the runner until the repository is private.** If a runner is already registered on the public repository,
stop it now (close `run.cmd`, or stop the service) and remove it under Settings > Actions > Runners.

## 1. Make the repository private

Settings > General > Danger Zone > Change repository visibility > Make private.

- Forks made while it was public stay public, and anything already copied stays copied.
- On a free personal account a private repository has **no branch protection** (GitHub Pro or higher is needed), and there is
  no merge queue (organisation-owned public repositories, or Enterprise Cloud, only).
- The `validate` workflow runs on GitHub's machines and uses your monthly Actions minutes once the repository is private.

## 2. Repository settings (Settings > Actions > General)

- Private repository, "Fork pull request workflows": leave **Run workflows from fork pull requests** unchecked.
- "Workflow permissions": **Read repository contents and packages permissions**; uncheck "Allow GitHub Actions to create and
  approve pull requests".
- If you ever make it public again: remove the runner first. "Require approval for all external contributors" is not enough on
  its own, because one careless click on Approve runs a stranger's code on your PC.

## 3. Who can still run code on the runner

Everyone with write access: any branch can carry a workflow that targets the runner, and so can anything that holds a token
with write access (tools and AI agents included). Give write access sparingly and read changes under `.github/` and `Tools/`
before they reach `main`.

## 4. A separate Windows account

1. Settings > Accounts > Other users > Add account > "I don't have this person's sign-in information" > "Add a user without a
   Microsoft account". Name it `ttrunner` and leave it a **Standard user**, not an administrator.
2. A standard user cannot read your user profile, but can usually read other drives and shared folders. Check that nothing
   private (keys, documents, Steam credentials) is readable there.
3. Install for all users: Unity **6000.4.0f1** (see `Game/ProjectSettings/ProjectVersion.txt`) with Windows build support, Git,
   Git LFS, and Python 3.11 or newer with "Add to PATH" (not the Microsoft Store version).
4. Sign in to Windows once as `ttrunner`, open Unity Hub, sign in and activate the licence, then close the editor.
   UNVERIFIED: that your Unity Personal licence activates for a second Windows account.
5. Still as `ttrunner`, in PowerShell:
   `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`
   `setx UNITY_EXE "C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe"` (adjust the path to your install).

## 5. Register the runner

1. Create `C:\actions-runner-tt` and give `ttrunner` full control of it.
2. On GitHub: Settings > Actions > Runners > New self-hosted runner > Windows, x64. Run the download commands it shows, in that
   folder, as `ttrunner`.
3. Run the `config.cmd` line it shows and add `--labels unity`. The token in that line is a secret that expires after an hour:
   do not paste it into a chat, a file or an agent. When asked whether to run as a service, answer **N**.
4. Start it only when you want jobs to run. From your own desktop session:
   `runas /user:.\ttrunner cmd`, then `cd /d C:\actions-runner-tt` and `run.cmd`. Close the window to stop it.
   The smoke run and the performance gate open a game window, so a service (no desktop) is not expected to work.
   UNVERIFIED: that the player renders when started this way.

## 6. First run

1. Actions > unity > Run workflow, branch `main`.
2. The first import of the project is slow and may exceed the 45 minutes of the compile job. `Game/Library` is kept between
   runs, so run it again.
3. Expect to fix things: none of the Unity jobs has ever run on GitHub. The demo package check may reject files that Unity
   itself writes into a build (for example a `..._DoNotShip` folder with `.pdb` files). UNVERIFIED.
4. Manual and nightly runs (02:00 UTC) open a muted game window on your desktop while the runner is on.

## What changed for pull requests

No Unity job runs on a pull request any more. To test a branch before merging, use Run workflow and pick the branch (only do
this for code you have read). Do not set `unity / compile-and-editmode` as a required check: it never reports on a pull
request, so the pull request would wait forever. Require `validate` instead.

## Removing the runner

Settings > Actions > Runners > the runner > Remove, and follow the `config.cmd remove` line it shows.
