# SPDX-License-Identifier: AGPL-3.0-only
"""Stop hook: an agent may not end its turn while the repo is red.

Runs the fast check (scripts/check.ps1) when the working tree differs from the last state that passed, and
blocks the stop with the check output if it fails. Unchanged trees cost nothing. The owner can bypass it
for a session with ECON_ALLOW_RED_STOP=1.
Shared by the engine and game repos (the game's settings call this file in the engine checkout).
"""
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

CHECK_SCRIPT = Path(__file__).resolve().parents[2] / "scripts" / "check.ps1"


def git(repo: Path, *args: str) -> str:
    return subprocess.run(["git", "-C", str(repo), *args], capture_output=True, text=True,
                          encoding="utf-8", errors="replace").stdout


def fingerprint(repo: Path) -> str:
    digest = hashlib.sha256()
    digest.update(git(repo, "rev-parse", "HEAD").encode())
    digest.update(git(repo, "diff", "HEAD", "--no-color").encode())
    for path in git(repo, "ls-files", "--others", "--exclude-standard").splitlines():
        digest.update(path.encode())
        try:
            digest.update((repo / path).read_bytes())
        except OSError:
            pass
    return digest.hexdigest()


def main() -> None:
    if os.environ.get("ECON_ALLOW_RED_STOP") == "1":
        sys.exit(0)
    event = json.load(sys.stdin)
    cwd = Path(event.get("cwd") or os.getcwd())
    top = git(cwd, "rev-parse", "--show-toplevel").strip()
    if not top:
        sys.exit(0)
    repo = Path(top)

    state_file = Path(git(repo, "rev-parse", "--git-dir").strip())
    state_file = (state_file if state_file.is_absolute() else repo / state_file) / "econ-last-green"
    current = fingerprint(repo)
    if state_file.exists() and state_file.read_text().strip() == current:
        sys.exit(0)

    result = subprocess.run(["pwsh", "-NoProfile", "-File", str(CHECK_SCRIPT)], cwd=repo,
                            capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode == 0:
        state_file.write_text(current)
        sys.exit(0)

    print(json.dumps({
        "decision": "block",
        "reason": "The repo is red, so you can't stop yet. Fix it, or revert your last change to get back to green "
                  "(to hand a question to the owner mid-task, get green first, e.g. git stash your attempt).\n\n"
                  + result.stdout[-6000:],
    }))
    sys.exit(0)


if __name__ == "__main__":
    main()
