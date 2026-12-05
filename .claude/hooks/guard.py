# SPDX-License-Identifier: AGPL-3.0-only
"""PreToolUse hook: owner-controlled files and dangerous git commands.

- Edits to quality settings, hooks, CI, licenses, golden files and goal statements are sent to the owner
  ("ask"): approved interactively, refused in unattended runs.
- Force pushes, pushes to main, hard resets and git clean are denied outright.
Shared by the engine and game repos (the game's settings call this file in the engine checkout).
"""
import json
import re
import sys

PROTECTED = [
    (re.compile(r"(^|/)quality/"), "quality settings"),
    (re.compile(r"(^|/)\.editorconfig$"), "editor settings"),
    (re.compile(r"(^|/)Directory\.(Build|Packages)\.props$"), "build settings"),
    (re.compile(r"(^|/)global\.json$"), "SDK pin"),
    (re.compile(r"(^|/)\.claude/(settings\.json|hooks/)"), "Claude Code hooks and permissions"),
    (re.compile(r"(^|/)scripts/check\.ps1$"), "the check gate"),
    (re.compile(r"(^|/)\.github/workflows/"), "CI"),
    (re.compile(r"(^|/)(LICENSE|CLA\.md)$"), "licensing"),
    (re.compile(r"\.verified\.[^/]+$"), "golden files"),
    (re.compile(r"(^|/)work/[^/]+/goal\.md$"), "the owner's goal statement"),
]

DANGEROUS_GIT = [
    (re.compile(r"\bgit\b[^|;&]*\bpush\b[^|;&]*(\s--force\b|\s-f\b|\s--force-with-lease\b|\s\+\S)"), "force push"),
    (re.compile(r"\bgit\b[^|;&]*\bpush\b[^|;&]*\s(\S+:)?(refs/heads/)?(main|master)\b"), "push to main"),
    (re.compile(r"\bgit\b[^|;&]*\breset\b[^|;&]*--hard\b"), "git reset --hard"),
    (re.compile(r"\bgit\b[^|;&]*\bclean\b[^|;&]*\s-[a-zA-Z]*f"), "git clean"),
    (re.compile(r"\bgit\b[^|;&]*\bbranch\b[^|;&]*\s-D\b"), "force-deleting a branch"),
]

WRITE_HINT = re.compile(r"(\bsed\b[^|;&]*\s-i|>|\btee\b|\brm\b|\bmv\b|\bcp\b|Set-Content|Out-File|Remove-Item|Move-Item|Copy-Item)")


def normalize(path: str) -> str:
    return path.replace("\\", "/")


def protected_reason(path: str):
    path = normalize(path)
    for pattern, reason in PROTECTED:
        if pattern.search(path):
            return reason
    return None


def respond(decision: str, reason: str) -> None:
    print(json.dumps({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": decision,
        "permissionDecisionReason": reason,
    }}))
    sys.exit(0)


def main() -> None:
    event = json.load(sys.stdin)
    tool = event.get("tool_name", "")
    tool_input = event.get("tool_input", {}) or {}

    if tool in ("Edit", "Write", "MultiEdit", "NotebookEdit"):
        path = tool_input.get("file_path") or tool_input.get("notebook_path") or ""
        reason = protected_reason(path)
        if reason:
            respond("ask", f"{normalize(path)} is owner-controlled ({reason}). Needs the owner's approval; "
                           "in an unattended run, park the question in the goal's questions.md instead.")

    if tool == "Bash":
        command = tool_input.get("command", "")
        for pattern, reason in DANGEROUS_GIT:
            if pattern.search(command):
                respond("deny", f"Not allowed: {reason}. Agents push only their own goal branches, never main, "
                                "and never rewrite or discard history.")
        if WRITE_HINT.search(command):
            for token in re.split(r"[\s'\"]+", command):
                reason = protected_reason(token) if token else None
                if reason:
                    respond("ask", f"This command may modify an owner-controlled file ({reason}): {token}")

    sys.exit(0)


if __name__ == "__main__":
    main()
