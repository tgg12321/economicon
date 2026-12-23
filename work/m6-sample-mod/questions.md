# Questions for the owner

None parked. The choices made along the way are below; reverse any of them.

## A1 (T1, 2026-12-23): The example mod is built in a folder of its own, away from the engine's own build
**Question:** How is the committed sample mod built outside the solution, and where do the tests and CI read
its laid-out `pack/` folder from?
**Options:**
- *Build it in place in the checkout and read `pack/` from `samples/SampleCodeMod/bin/...`, with a committed
  CI step.* Measured in this session: it does not build at all. `NU1008` - the repository turns Central
  Package Management on (`Directory.Packages.props:3`), so a project inside it may not write a `Version` on a
  `PackageReference`, which is exactly what a modder's project does. Making it build in place would mean
  stripping the version out of the sample or giving the sample stopper files whose only job is to fend off
  the repository. `quality/Economicon.props:108` would also stamp the tier a second time over the SDK's own.
- *Copy the committed folder out of the checkout and build it there from the packed feed, reading `pack/` from
  that folder's own `bin/Debug/net10.0/pack`.* Measured: 8.4s by hand for restore and build, about 10s added
  to the slow tier, sharing the one `dotnet pack` the test run already does.
**Chosen:** copy out and build outside (`SampleCodeModBuildTests`), reusing `PackedFeed`, `ScratchFolder` and
`DotnetBuild` from the SDK goal. Nothing of the repository sits above the copy, so "builds from the packages
alone" is proved by construction rather than asserted, and no CI step and no committed build output is needed.
**To change it later:** the fixture's `OneTimeSetUp` and the one path in `SampleCodeModBuildTests`; nothing in
the sample mod or the guide depends on it. The guide's own test (`ModdingGuideTests`) is built the same way and
would move with it.
