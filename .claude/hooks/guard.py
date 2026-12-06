# SPDX-License-Identifier: AGPL-3.0-only
"""PreToolUse hook: owner-controlled files and dangerous commands.

- Writes to owner-controlled paths (quality/protected-paths.txt) or outside the repo go to the owner ("ask"):
  approved interactively, refused in unattended runs. A goal's approved goal.md can grant its own goal branch
  specific grantable paths ("Owner files this goal may change"); those writes pass.
- History-destroying git (force push, pushing to or deleting main, hard reset, git clean, force-deleting
  branches) and merging pull requests are denied outright; other gh commands outside a read/PR-create
  allowlist go to the owner.
- Fails closed: if this hook itself errors, the tool call is blocked.
check.ps1 re-checks protected paths on goal branches, so anything this heuristic misses is still caught.
Shared by the engine and game repos (the game's settings call this file in the engine checkout).
"""
import json
import os
import re
import shlex
import subprocess
import sys
import tempfile
from pathlib import Path

ENGINE_ROOT = Path(__file__).resolve().parents[2]
FILE_TOOLS = ("Edit", "Write", "MultiEdit", "NotebookEdit")
SHELL_TOOLS = ("Bash", "PowerShell")
WRITE_VERBS = {"tee", "rm", "mv", "cp", "install", "truncate", "touch", "set-content", "add-content", "out-file",
               "remove-item", "move-item", "copy-item", "new-item", "rename-item", "clear-content"}
INTERPRETERS = {"python", "python3", "py", "node", "pwsh", "powershell", "perl", "ruby"}
GH_ALLOWED = {("pr", "create"), ("pr", "view"), ("pr", "list"), ("pr", "diff"), ("pr", "checks"), ("pr", "status"),
              ("run", "list"), ("run", "view"), ("run", "watch"), ("issue", "view"), ("issue", "list"),
              ("repo", "view"), ("auth", "status")}
NULL_TARGETS = {"/dev/null", "nul", "$null"}
GRANT_HEADING = "## Owner files this goal may change"


def load_protected_rules():
    rules = []
    for line in (ENGINE_ROOT / "quality" / "protected-paths.txt").read_text(encoding="utf-8").splitlines():
        if line and not line.startswith("#"):
            parts = line.split("\t")
            why = parts[1] if len(parts) > 1 else ""
            grantable = len(parts) > 2 and parts[2].strip().lower() == "grantable"
            rules.append((re.compile(parts[0], re.IGNORECASE), why, grantable))
    return rules


def goal_branch(root):
    """The branch whose goal this checkout works on (empty if in doubt). check.ps1 decides it the same way.

    A review worktree is detached at a commit of the goal it reviews: when exactly one goal branch, local or on
    origin, contains that commit, it is that goal's work. A commit that is already part of main is nobody's
    goal work. Never on a CI runner or for a pull request.
    """
    def run(*arguments):
        return subprocess.run(["git", "-C", str(root), *arguments],
                              capture_output=True, text=True, timeout=5, check=False)

    branch = run("branch", "--show-current").stdout.strip()
    if branch or os.environ.get("GITHUB_ACTIONS") or os.environ.get("GITHUB_HEAD_REF"):
        return branch
    if any(run("merge-base", "--is-ancestor", "HEAD", main).returncode == 0 for main in ("refs/remotes/origin/main", "refs/heads/main")):
        return ""
    containing = run("for-each-ref", "--contains", "HEAD", "--format=%(refname)",
                     "refs/heads/goal", "refs/remotes/origin/goal").stdout.split("\n")
    names = {re.sub(r"^refs/(heads|remotes/origin)/", "", name) for name in containing if name}
    return names.pop() if len(names) == 1 else ""


def load_grants(root):
    """Owner files the approved goal.md of this worktree's goal branch lets that goal change (none if in doubt).

    check.ps1 reads the same section by the same rules: the status comes from the header above the first
    section; grants are the top-level "- `path`" bullets directly under the grant heading, up to the next
    heading of any level, ignoring fenced code.
    """
    branch = goal_branch(root)
    goal = re.fullmatch(r"goal/([a-z0-9][a-z0-9-]*)", branch)
    statement = root / "work" / goal.group(1) / "goal.md" if goal else None
    if not statement or not statement.is_file():
        return []
    grants, approved, inside, fenced, section_seen = [], False, False, False, False
    for line in statement.read_text(encoding="utf-8").splitlines():
        if line.lstrip().startswith("```"):
            fenced = not fenced
            continue
        if fenced:
            continue
        if re.match(r"#{1,6}\s", line):
            section_seen = section_seen or line.startswith("##")
            inside = line.strip() == GRANT_HEADING
            continue
        if not section_seen and re.match(r"\s*-\s*\*\*Status:\*\*\s*approved\s*$", line, re.IGNORECASE):
            approved = True
        grant = re.match(r"- `([^`]+)`", line) if inside and approved else None
        if grant:
            grants.append(grant_pattern(grant.group(1)))
    return grants


def grant_pattern(grant):
    """A granted path is literal except `*` (within one folder), `**` (across folders) and a leading `**/`
    (any folder, including none)."""
    grant = grant.strip().replace("\\", "/")
    prefix = ""
    if grant.startswith("**/"):
        prefix, grant = "(?:.*/)?", grant[3:]
    return re.compile(prefix + "".join(".*" if part == "**" else "[^/]*" if part == "*" else re.escape(part)
                                       for part in re.split(r"(\*\*|\*)", grant)), re.IGNORECASE)


def respond(decision, reason):
    print(json.dumps({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": decision,
        "permissionDecisionReason": reason,
    }}))
    sys.exit(0)


class Guard:
    def __init__(self, event):
        self.repo = Path(os.environ.get("CLAUDE_PROJECT_DIR") or event.get("cwd") or os.getcwd()).resolve()
        self.cwd = Path(event.get("cwd") or self.repo)
        self.rules = load_protected_rules()
        self.allowed_outside = [Path(tempfile.gettempdir()).resolve(), Path.home() / ".claude" / "projects"]
        # Sibling worktrees of the same repo (<repo>--<goal>, <repo>--<goal>--adversary) are this repo's own.
        self.sibling_prefix = self.repo.name.split("--")[0].lower() + "--"
        self.grants = {}

    def check_path(self, raw):
        """Returns a reason string if writing to this path needs the owner, else None."""
        if not raw or raw.lower() in NULL_TARGETS or raw.startswith("-"):
            return None
        path = Path(os.path.expanduser(raw.strip("'\"")))
        path = (path if path.is_absolute() else self.cwd / path).resolve()
        root = self.repo
        if path.is_relative_to(self.repo.parent) and not path.is_relative_to(self.repo):
            sibling = path.relative_to(self.repo.parent).parts[0]
            if sibling.lower().startswith(self.sibling_prefix):
                root = self.repo.parent / sibling
        try:
            relative = path.relative_to(root).as_posix()
        except ValueError:
            if any(path.is_relative_to(ok) for ok in self.allowed_outside):
                return None
            return f"{path.as_posix()} is outside this repo"
        for pattern, why, grantable in self.rules:
            if pattern.search(relative):
                if grantable and self.is_granted(root, relative):
                    return None
                return f"{relative} is owner-controlled ({why})"
        return None

    def is_granted(self, root, relative):
        if root not in self.grants:
            self.grants[root] = load_grants(root)
        return any(grant.fullmatch(relative) for grant in self.grants[root])

    def check_command(self, command):
        for segment in re.split(r"\|\||&&|[;|\n]", command):
            tokens = split_tokens(segment)
            if not tokens:
                continue
            verdict = self.check_git(tokens) or self.check_gh(tokens)
            if verdict:
                return verdict
            reason = self.check_writes(segment, tokens)
            if reason:
                return ("ask", f"This command may modify a path that needs the owner: {reason}")
        return None

    def check_writes(self, segment, tokens):
        targets = [m.group(1) for m in re.finditer(r"(?<![<>&])>{1,2}\s*(?!&)([^\s;&|]+)", segment)]
        verb = tokens[0].lower()
        if verb in WRITE_VERBS:
            targets += tokens[1:]
        if verb == "sed" and any(t == "-i" or t.startswith("-i") or t.startswith("--in-place") for t in tokens):
            targets += tokens[1:]
        if verb == "git" and len(tokens) > 1 and git_subcommand(tokens) in ("checkout", "restore"):
            targets += tokens[tokens.index("--") + 1:] if "--" in tokens else []
        if verb in INTERPRETERS and any(t in ("-c", "-e", "-command") for t in (x.lower() for x in tokens)):
            targets += re.findall(r"[\w./\\-]+", segment)
        for target in targets:
            reason = self.check_path(target)
            if reason:
                return reason
        return None

    @staticmethod
    def check_git(tokens):
        if tokens[0] != "git":
            return None
        sub = git_subcommand(tokens)
        args = tokens[tokens.index(sub) + 1:] if sub in tokens else []
        flags = [a for a in args if a.startswith("-")]
        short = "".join(a[1:] for a in flags if re.fullmatch(r"-[A-Za-z]+", a))
        refs = [a for a in args if not a.startswith("-")]
        deny = None
        if sub == "push":
            if "f" in short or "d" in short or any(f.startswith(("--force", "--mirror", "--delete", "--all", "--prune"))
                                                   for f in flags):
                deny = "force push, mirror or deleting remote branches"
            elif any(r.startswith(("+", ":")) or re.search(r"(^|:)(refs/heads/)?(main|master)$", r) for r in refs[1:]):
                deny = "pushing to main or rewriting a remote branch"
        elif sub == "reset" and "--hard" in flags:
            deny = "git reset --hard"
        elif sub == "clean" and ("f" in short or "--force" in flags):
            deny = "git clean"
        elif sub == "branch" and ("D" in short or ({"-d", "--delete"} & set(flags) and {"-f", "--force"} & set(flags))):
            deny = "force-deleting a branch"
        elif sub in ("filter-branch", "filter-repo", "update-ref", "replace"):
            deny = f"git {sub}"
        elif sub == "reflog" and "expire" in refs:
            deny = "expiring the reflog"
        if deny:
            return ("deny", f"Not allowed: {deny}. Agents push only their own goal branches, never main, and never "
                            "rewrite or discard shared history.")
        return None

    @staticmethod
    def check_gh(tokens):
        if tokens[0] != "gh" or len(tokens) < 2:
            return None
        pair = (tokens[1], tokens[2] if len(tokens) > 2 else "")
        if pair == ("pr", "merge"):
            return ("deny", "Not allowed: merging pull requests is the owner's decision.")
        if pair not in GH_ALLOWED:
            return ("ask", f"gh {' '.join(pair)} is outside the allowed set (PR create/view, run status); "
                           "needs the owner.")
        return None


def split_tokens(segment):
    try:
        return shlex.split(segment, posix=True)
    except ValueError:
        return segment.split()


def git_subcommand(tokens):
    """First non-option token after `git`, skipping global options that take a value (-C dir, -c key=value)."""
    i = 1
    while i < len(tokens):
        token = tokens[i]
        if token in ("-C", "-c", "--git-dir", "--work-tree", "--namespace"):
            i += 2
        elif token.startswith("-"):
            i += 1
        else:
            return token
    return ""


def main():
    event = json.load(sys.stdin)
    tool = event.get("tool_name") or ""
    tool_input = event.get("tool_input") or {}
    guard = Guard(event)

    if tool in FILE_TOOLS:
        reason = guard.check_path(tool_input.get("file_path") or tool_input.get("notebook_path") or "")
        if reason:
            respond("ask", f"{reason} and the goal's goal.md does not grant it. Needs the owner's approval; in an "
                           "unattended run, park the question in the goal's questions.md instead.")
    elif tool in SHELL_TOOLS:
        verdict = guard.check_command(str(tool_input.get("command") or ""))
        if verdict:
            respond(*verdict)
    sys.exit(0)


if __name__ == "__main__":
    try:
        main()
    except SystemExit:
        raise
    except Exception as error:  # fail closed: a broken guard must not silently allow everything
        print(f"guard.py failed ({error!r}); blocking this tool call to be safe.", file=sys.stderr)
        sys.exit(2)
