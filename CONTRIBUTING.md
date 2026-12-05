# Contributing

This engine is developed primarily by its maintainer. Issues and discussion are welcome.

## License and CLA

The engine is licensed under the **GNU Affero General Public License v3.0 only** (see `LICENSE`).
Pull requests can only be merged after the author has agreed to the **Contributor License Agreement**
in [`CLA.md`](CLA.md); sign it by adding the line given at the end of that file to your first pull
request. Pull requests without it will be closed unmerged.

## Before opening a pull request

- `dotnet build -c Release` and `dotnet test` pass with zero warnings.
- New code follows `CLAUDE.md` (determinism rules, no static mutable state, NativeAOT-compatible).
- Each source file starts with the SPDX header `// SPDX-License-Identifier: AGPL-3.0-only`.
- Commit messages follow `<type>: <summary>` (feat, fix, refactor, perf, test, chore, docs).
