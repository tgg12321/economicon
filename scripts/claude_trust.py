# SPDX-License-Identifier: AGPL-3.0-only
"""Mark folders as trusted in ~/.claude.json, as accepting Claude Code's trust dialog would.

Claude Code ignores a folder's hooks, permissions and CLAUDE.md imports from outside it (the sibling engine
checkout) until the folder is trusted. Used for goal worktrees, which are the owner's own repos.
Usage: python3 scripts/claude_trust.py <folder> [<folder> ...]
"""
import json
import os
import sys
from pathlib import Path

config = Path.home() / ".claude.json"
if not config.exists():
    sys.exit(0)
data = json.loads(config.read_text(encoding="utf-8"))
projects = data.setdefault("projects", {})
for folder in sys.argv[1:]:
    entry = projects.setdefault(str(Path(folder).resolve()).replace("\\", "/"), {})
    entry["hasTrustDialogAccepted"] = True
    entry["hasClaudeMdExternalIncludesApproved"] = True
    entry["hasClaudeMdExternalIncludesWarningShown"] = True
temp = config.with_suffix(".json.econ-tmp")
temp.write_text(json.dumps(data, indent=2), encoding="utf-8")
os.replace(temp, config)
