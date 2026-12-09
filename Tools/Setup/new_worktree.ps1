param([Parameter(Mandatory)][string]$Task, [Parameter(Mandatory)][string]$Lane, [string]$Slug = 'work')
$ErrorActionPreference = 'Stop'
$root = (git rev-parse --show-toplevel); $wt = Join-Path (Split-Path $root -Parent) "TT-worktrees\$Task"
if (Test-Path $wt) { throw "Worktree $wt already exists; refusing to overwrite." }
git fetch origin; git worktree add -b "agent/$Lane/$Task-$Slug" $wt origin/main
Write-Host "Worktree: $wt (Library cache is per worktree; see GITHUB_AND_DEVOPS_GUIDE for seeding)"
