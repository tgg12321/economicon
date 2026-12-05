# SPDX-License-Identifier: AGPL-3.0-only
"""Stop hook: an agent may not end its turn while the repo is red.

Runs the fast check (scripts/check.ps1) when the repo (or, for a game repo, the engine checkout it builds
against) differs from the last state that passed, and blocks the stop with the check output if it fails.
Unchanged trees cost nothing. If the same red state has been blocked three times, the stop is let through and
recorded in <git dir>/econ-red-stop, so a session that cannot get green ends instead of spinning; the autopilot
runs its own check after every session. The owner can bypass the gate with ECON_ALLOW_RED_STOP=1.
Shared by the engine and game repos (the game's settings call this file in the engine checkout).
"""
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

ENGINE_ROOT = Path(__file__).resolve().parents[2]
CHECK_SCRIPT = ENGINE_ROOT / "scripts" / "check.ps1"
MAX_BLOCKS_PER_STATE = 3


def git(repo, *args):
    return subprocess.run(["git", "-C", str(repo), *args], capture_output=True, text=True,
                          encoding="utf-8", errors="replace").stdout


def add_tree_state(digest, repo):
    digest.update(git(repo, "rev-parse", "HEAD").encode())
    digest.update(git(repo, "diff", "HEAD", "--no-color", "--no-ext-diff").encode())
    for path in git(repo, "ls-files", "--others", "--exclude-standard", "-z").split("\0"):
        if path:
            digest.update(path.encode())
            try:
                digest.update((repo / path).read_bytes())
            except OSError:
                pass


def fingerprint(repo):
    digest = hashlib.sha256()
    add_tree_state(digest, repo)
    if repo.resolve() != ENGINE_ROOT:
        add_tree_state(digest, ENGINE_ROOT)
    return digest.hexdigest()


def git_dir(repo):
    path = Path(git(repo, "rev-parse", "--git-dir").strip())
    return path if path.is_absolute() else repo / path


def block(reason):
    print(json.dumps({"decision": "block", "reason": reason}))
    sys.exit(0)


def main():
    if os.environ.get("ECON_ALLOW_RED_STOP") == "1":
        sys.exit(0)
    event = json.load(sys.stdin)
    start = Path(os.environ.get("CLAUDE_PROJECT_DIR") or event.get("cwd") or os.getcwd())
    top = git(start, "rev-parse", "--show-toplevel").strip()
    if not top:
        sys.exit(0)
    repo = Path(top)
    state_dir = git_dir(repo)
    green_file = state_dir / "econ-last-green"
    blocks_file = state_dir / "econ-stop-blocks"

    current = fingerprint(repo)
    if green_file.exists() and green_file.read_text().strip() == current:
        sys.exit(0)

    result = subprocess.run(["pwsh", "-NoProfile", "-File", str(CHECK_SCRIPT)], cwd=repo,
                            capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode == 0:
        green_file.write_text(current)
        blocks_file.unlink(missing_ok=True)
        sys.exit(0)

    previous = blocks_file.read_text().split() if blocks_file.exists() else []
    count = int(previous[1]) + 1 if len(previous) == 2 and previous[0] == current else 1
    if count > MAX_BLOCKS_PER_STATE:
        (state_dir / "econ-red-stop").write_text(current)
        blocks_file.unlink(missing_ok=True)
        sys.exit(0)
    blocks_file.write_text(f"{current} {count}")

    block("The repo is red, so you can't stop yet. Fix it, or revert your uncommitted change to get back to "
          "green (git checkout -- <files> and delete new files; don't use git stash, worktrees share it). "
          "If you need the owner, get green first, then park the question in the goal's questions.md.\n\n"
          + result.stdout[-6000:])


if __name__ == "__main__":
    try:
        main()
    except SystemExit:
        raise
    except Exception as error:  # fail closed: a broken gate must not wave red work through
        print(f"stop_gate.py failed ({error!r}); fix the environment (python3, pwsh, git) before stopping.",
              file=sys.stderr)
        sys.exit(2)
