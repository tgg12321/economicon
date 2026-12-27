<!-- SPDX-License-Identifier: AGPL-3.0-only -->

# Planted faults

A scenario here asks a game to break one of its own rules on a named tick, so that a failure can be looked at
on purpose: the run fails, leaves a failure bundle beside its report, and `econ replay` of that bundle meets
the same failure again. That is what proves a failure bundle is worth leaving (design section 9).

These files are kept out of `scenarios/` itself, where every file is

- played as 2 and as 4 peers and expected to pass, and
- recorded with the JIT build and replayed with the NativeAOT one and expected to pass both times,

which a run that is meant to fail would redden.

Run one, and reproduce what it left, from the root of the repository:

```
dotnet run --project src/Economicon.Cli -- run scenarios/planted-faults/idle-planted-fault.json --runs runs
dotnet run --project src/Economicon.Cli -- replay runs/<run id>/failure.ebun --pack samples/IdleGame/pack
```
