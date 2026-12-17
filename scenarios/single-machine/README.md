<!-- SPDX-License-Identifier: AGPL-3.0-only -->

# Single-machine scenarios

Scenarios here build a world whose state holds decimal numbers, or whose systems are of the authority tier.
What such a run computes holds on the machine and the build that computed it alone (design section 5), so
these files are kept out of `scenarios/` itself, where every file is also

- played as 2 and as 4 peers and expected to pass, which a world holding decimal numbers is refused for, and
- recorded with the JIT build and replayed with the NativeAOT one, which only the lockstep tier promises.

Run one the way any other scenario is run:

```
dotnet run --project src/Economicon.Cli -- run scenarios/single-machine/decimal-load.json
```
