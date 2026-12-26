# Questions for the owner

Nothing waits for you. The choices made along the way are below; reverse any of them.

## Q1 (T9, 2026-12-25): When should the example mod's screen be photographed on all three systems?
**Decision:** Should the three machines draw the mod's new screen now, or when this work is merged?
**Why it matters:** The check that the screen looks the same on Windows, Linux and a Mac has nothing to
compare against until each has drawn it once, and only you can start that run.
**Choices:**
- **Start a run on this branch now** (recommended): the three pictures are taken, saved and the check turns
  green before you ever look at the merge.
- **Let the pull request take two of them**: Windows and Linux are drawn by the pull request itself, the
  Mac needs a run you start anyway, and the check stays red until both are in.
- **Turn the picture check on later**: merge the screen with only its other two checks, and photograph it in
  a goal of its own afterwards.
**Recommendation:** The run takes minutes and nothing else is waiting on it; one start by you finishes the
last thing this work promised, and the pull request arrives green.
**Question:** Where do the three `codemod` reference pictures come from, given that a session may not start a
run and that the Mac captures only on `schedule` and `workflow_dispatch`?
**Context:** `.github/workflows/ci.yml:694-732` now builds both halves of the mod, captures the case
`codemod` and compares it against `.github/sample-screen-references/screen-<trail>-codemod.png`, on the
machines `.github/ci-machines.ps1` marks `captures`. No such picture is committed, so every comparison step
is red. `gh workflow run` is outside the set a session may call and `gh run download` is blocked by the guard
hook (both confirmed this session); `work/m5-sample-screen/progress.md` records the same wall for T7, whose
references came from the dispatched run 51755783928. `.github/ci-machines.ps1:45` adds `macos-latest` only
for `schedule` and `workflow_dispatch`, so a pull request alone can never cover all three.
**Options:**
- *A `workflow_dispatch` of `check` on `goal/m6-sample-mod`*: draws all three, a session then commits the
  pictures with their provenance and adds `codemod` to `SampleScreenReferenceTests.Cases`, and the comparison
  is green on the pull request.
- *The pull request's own run*: draws `windows-x64` and `linux-x64` only; the Mac still needs a dispatch,
  and the job stays red in between.
- *Hold the comparison step back until the pictures exist*: keeps CI green, but the third acceptance item of
  T9 is then unproved in CI, which is the item itself.
**Answer:** The first, started by the orchestrator under the owner's standing "go with your recommendations":
run 51906762663 drew all three, and they are committed with their provenance.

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

## A4 (T9, 2026-12-25): Owner review: the mod's screen arrives as a second pack, not inside the mod's own
**Question:** Where do the sample mod's presentation assembly and its screen's layout live?
**Options:**
- *Inside `samples/SampleCodeMod/pack`, as a second assembly and a `defs/screens.json` of its own.* One pack
  to install and one folder for a modder to copy. It changes the pack T1 to T8 are proved against and the
  pack `docs/modding/code-mods.md` walks a modder through, and it would make the manifest of the mod a modder
  copies name a drawing assembly whether or not that modder wants a screen.
- *A second pack, `sample.code.screens`, depending on `sample.code`.* What the idle game's C# mod already
  does (`samples/IdleGameCodeMod.Screens`), and what a player installs: the half that ticks and the half that
  draws, each with its own tier. The mod's own pack and its guide are untouched. Two folders to copy instead
  of one.
**Chosen:** the second pack. It leaves the finished half of this goal alone, it matches the only other C# mod
in the repository that brings a screen, and a modder who wants no screen copies one folder as before. The
screens pack names only its own drawing assembly; the simulation assembly rides in its `code/` folder as the
library it compiles against, which is what the loader already supports for a carried library.
**To change it later:** the two files of the screens pack move into the mod's pack, its manifest gains one
assembly, and the capture's `--mod` line drops a folder. Nothing in the engine or the loader would change.

## A5 (T9, 2026-12-25): Owner review: the sample screen takes mod packs by name on its command line
**Question:** How does the sample screen's program load the mod, without any file of it naming the mod?
**Options:**
- *A new `--variant` beside `base` and `modded`.* One word on the command line, and the variant's packs are
  listed in the program: `SampleScreenPacks` would name the mod's two folders, which is exactly the shortcut
  the engine's own naming rule forbids a sample from having.
- *A repeatable `--mod <pack folder>`.* The caller names the folders; the program knows only that some packs
  were handed to it. Mirrors how the idle game's program takes mods, and the same option drives the test, the
  CI capture and a run by hand.
**Chosen:** `--mod`, repeatable. The program names no mod, the three callers of it use one option, and a
second mod costs another `--mod` rather than another variant.
**To change it later:** `SampleScreenArguments` and `SampleScreenPacks.RootsFor`; the capture helper's `-Mods`
line would follow. No pack and no test fixture depends on the spelling.

## A6 (T9, 2026-12-25): The mod's screen writes its labels as text, not as wordings in a text table
**Question:** Does the mod's screen use `says` with `engine:ui-text` wordings, or literal `text`?
**Options:**
- *Wordings in a text table, as the idle game's mods do.* Measured in this session: it cannot work here. A
  wording needs a text table, a text table needs an `engine:ui-language` def, and only the base pack of a load
  may declare one. The sample screen's pack declares none, so the load refuses with `'en' is no language any
  pack of this load declares`. Making it work means changing the pack the mod sits over, which is not this
  task.
- *Literal `text`, as the pack it sits over writes its own labels.* Works as it stands, and matches every
  label already on the screen the mod is reached from.
**Chosen:** literal text. The mod reads the same as the screen it extends, and nothing outside this task has
to change.
**To change it later:** the sample screen's own pack would declare a language and its own wordings first;
after that the mod's four labels become `says` with a table of its own, and the picture stays the same.
