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

## A2 (T2, 2026-12-23): The test sets up the run that proves the example mod, rather than a kept file
**Question:** Where does the scenario that runs the sample mod beside the sample base pack live?
**Options:**
- *Committed beside the sample, as the data-only sample mod's scenario is
  (`samples/SampleDataMod/scenarios/pack-and-mod.json`).* It cannot work here: a scenario names its packs
  relative to its own folder, the pack a code mod is loaded from is the one its build lays out under
  `bin/`, and `SampleCodeMod_NamesNoPathOutOfItsOwnFolder` keeps every path the sample writes inside its own
  folder. A scenario in the sample's folder would have to name a build output; one outside it would have to
  name a path out of that folder.
- *Written by the test next to the pack the build laid out, with both pack folders as rooted paths, which a
  scenario file leaves as it is (`ScenarioFile.PacksOf`).* The folder only exists once the mod has been
  built, which is also true on a modder's own disk.
**Chosen:** written by the test (`SampleCodeModRunTests.WriteTheScenario`). The run it describes is the one
goal.md names under *How the owner will check it*, and T8 puts the same steps on the guide's page, where a
modder follows them in their own folder.
**To change it later:** one method of that fixture. A committed scenario would need either a pack folder
committed beside the code, which T1 ruled out, or a path out of the sample's folder, which a test forbids.

## A3 (T6, 2026-12-24): The three systems are compared on the mod's results and its content, not its bytes
**Question:** What of a sample mod built on each system can the three machines be compared over, given that
each machine compiles the mod's assembly itself?
**Options:**
- *Compare the whole content fingerprint, as the committed packs are compared.* Measured in this session: it
  cannot work. The fingerprint folds in a hash over the bytes of every assembly the packs brought
  (`src/Economicon.Sim/ContentFingerprint.cs:52`), and two builds of the one source do not share those - the
  same sample built in two folders on this PC gave assemblies hashed `a83f3aa1ce8ca57b` and `74ef7309bbff49ef`
  and so fingerprints `0x1E8E7BA491406561` and `0xE60FE55CEB6810D4`. A plain `dotnet build` stamps the path of
  the debug file into the assembly, and three runners have three paths.
- *Build the mod once on Linux and send that pack to the other two.* The whole fingerprint could then be
  compared, but no machine but one would ever build the mod, which is the half of this that can fail on a
  system of its own.
- *Each machine builds the mod, and what is compared is the state the run reached at every tick and the
  content of the load: the packs with their versions and the hash over every resolved def
  (`0xA5712AEC575D75A6`, the same for both builds above).*
**Chosen:** the third. Each system builds the mod, so a system the SDK does not build on fails there, and the
numbers compared are the ones the mod's code actually decides. That the same assembly *file* gives the same
fingerprint on every machine is already proved, over a committed pack, by the code fingerprint goal's own line
in the same comparison (`testmods:code-pack`).
**To change it later:** the build would have to be made byte-reproducible across machines (a path map and no
debug file), and then one field added to the content line in `.github/sample-mod-trail.ps1` and to the test
that reads it. Nothing in the mod, the guide or the engine would move.
