# Questions for the owner

Nothing is waiting on the owner. Technical assumptions agents made and carried on with are listed here as
`A` entries as the work reaches them; the entries headed `Owner review:` are the ones worth a look at the end.

## A1 (T2, 2026-12-23): The code is spelled out in a refusal only when a pack brought some
**Question:** Should `WithItsParts()` write `code: none` for a run whose packs carry no code, as it writes
`packs: none` and `modules: none`?
**Options:**
- *Leave the part out when it is empty.* Every refusal message and golden of a run without code mods reads
  exactly as it read before the part existed, which is what goal.md asks for under *Nothing moves without code
  mods* and what T2's first acceptance item spells out ("goldens pass unedited"). Two goldens carry the text
  (`ReplayRefusedJson.verified.txt`, `ReplayStoppedAtAReloadJson.verified.txt`).
- *Write `code: none`.* Reads uniformly with the other two lists, and says out loud that neither side brought
  code. It re-records two goldens and changes the wording of every refusal in a game with no code mods.
**Chosen:** Leave it out. An empty pack list is a statement about a run ("it read no pack at all"); an empty
code part is not - no pack of the run carries code, so there is nothing of the run to name. The number is
unaffected either way: `ValueOf` writes no `code` line for an empty part.
**To change it later:** one branch in `ContentFingerprint.WithItsParts`, the two goldens re-recorded, and the
one test that pins the no-code text (`WithItsParts_AFingerprintOfPacksThatBroughtNoCode_LeavesTheCodeOut`).

## A2 (T2, 2026-12-23): Every caller of the fingerprint now says what code it loaded, even when none
**Question:** Should the code part reach `ContentFingerprint.Of` as a required argument, or as an optional one
that defaults to no code?
**Options:**
- *Required.* No caller can build a fingerprint that silently leaves out code it did in fact load, which in a
  type whose whole job is to be exactly right is the failure worth preventing. It costs an explicit `[]` at
  every call site that has no code yet - 9 in `src/`, 20 in tests - and each is a visible place for T3, T4 and
  T6 to fill in.
- *Optional, defaulting to none.* No call site moves at all. The public API analyzer refuses it outright:
  `Of` is overloaded, and RS0026 bans optional parameters on an overloaded public method
  ("Do not add multiple overloads with optional parameters").
- *A second overload beside the three-argument one.* Allowed by the analyzer and moves no call site, but
  leaves two ways to build the same value, one of which quietly drops the code.
**Chosen:** Required, with the code part sitting where it is compared - after the modules, before the content
hash. T2's first acceptance item asks that the existing fingerprint tests pass "unedited"; what it is after is
that the numbers, goldens and recorded fingerprints do not move, and they do not. What moved is argument
lists: an added `[]`, with no expectation of any test touched.
**To change it later:** give the parameter a default (which needs RS0026 to stop applying) or add the second
overload; no stored format and no number depends on the choice.

## A3 (T3, 2026-12-23): Owner review: A rebuilt mod does not stop an old save loading; the game says so
**Question:** What should happen to a player's save when he loads it after the mod that made it was
rebuilt under the version number it already had?
**Options:**
- *Load it and say the code changed (chosen).* The save opens as it always did, and the run says which mod's
  code is not the code the save was made with. A player who updates a mod keeps his games. What he does not
  get is a guarantee: the mod's new code may read the old state differently, and nothing can tell him in
  advance whether it will, because only the mod's own code knows what it changed.
- *Refuse it.* No save is ever opened by code that did not write it, so no game can quietly go wrong. Every
  mod update would end every game made with that mod, which is the risk goal.md names under "Risks and
  unknowns" - and a mod author who rebuilds for a one-line fix would break his players' games.
- *Ask the player.* He is told and chooses. Nothing in the engine asks a player anything yet: that is a
  game's screen, and this goal builds no screens.
**Chosen:** Load it and say the code changed, which is the engine's existing rule for a changed module: a
save is refused for a module the world has not got, or has at another version, and a mod rebuilt under its
old version is neither. The new part is that the run now says which pack's code moved, where before it could
not know. A mod whose code is gone altogether is still refused, with the same list of what the save needs
that it always gave.
**To change it later:** the save already carries everything a refusal would need, so refusing instead is one
check in the loader and its message; a save written today would be refused by a build that made that change.

## A4 (T4, 2026-12-23): A game claims at most 256 mod assemblies when it starts a multiplayer game
**Question:** How many assemblies may a peer name in the one message it sends before the first tick, when a
save and a replay each allow 1,024?
**Options:**
- *256, as many as the packs a claim already carries (chosen).* A claim is read under a byte limit that has
  to fit one message of the transport, and the largest claim has to fit the limit a session of the engine's
  own capacities gives it (`PlaySessionBuilder.DefaultMessageByteLimit`, 163,853 bytes). With 256 packs,
  256 modules and 256 assemblies each named at the longest a name may be, the largest claim is 120,853 bytes;
  at 1,024 assemblies it would be 323,605, which no default session could send.
- *1,024, the same number as a save and a replay.* One number everywhere, at the cost of a message limit
  raised for every session whether it loads code or not, or of a claim that has to be split across messages -
  and the session protocol sends one message per claim by design.
**Chosen:** 256. A game that loaded more than 256 assemblies is refused where the claim is written
(`SessionStartClaim.Write`) rather than where it is read, so no peer can send a claim no peer could take
back. A mod brings one assembly, or two with a private library, so 256 is a hundred-mod game with libraries.
**To change it later:** the constant and the message limit a session is built with; a build with a higher
number can read every claim written at this one, because the count is in the message.

## A5 (T6, 2026-12-23): The pack check hashes a mod's code without running a line of it
**Question:** Where does `econ content validate` get the code it fingerprints, given that the number it
prints has to be the number a run over the same packs takes?
**Options:**
- *From `LoadedCode.Of(packs)`, the same load a run's code part comes from (chosen).* The assemblies are
  opened and hashed and no module is made out of any of them, which is the line `m6-mod-loader` drew: a host
  shows a player its mods before a line of mod code runs. The code part of the number is then exactly a run's.
  The modules part stays the host's own catalog, so for a pack whose module only the pack brings the whole
  number still differs from a run's by that module - a host that holds the mod's module prints the run's
  number, which is what the test pins.
- *From `PackModules.Of(code)` as well, so the modules part holds the pack's own modules too.* The whole
  number would equal a run's for any host. It costs making one module of every mod's code to read its
  identity (`PackModules` calls `declaration.New()`), which is mod code running inside a verb whose whole
  point is to report on content before that happens.
- *Nowhere: keep printing the number with no code part.* Two builds of one mod under one version would print
  one number here and be told apart by every save, replay and session start, which is the bug this goal is about.
**Chosen:** the first. `econ content code` prints the hashes themselves, so the code part is readable off
this tool either way, and no mod constructor runs to get a number.
**To change it later:** one call in `ContentCommand.TheCodeOf` and the modules the fingerprint is handed;
nothing written to disk holds this choice, so a later build may print a different number for the same packs.

## A6 (T6, 2026-12-23): The pack check now reports a mod whose code will not load
**Question:** Should `econ content validate` report a fault for a pack whose code cannot be loaded, now that
it loads that code for the fingerprint?
**Options:**
- *Report it, as any other content fault (chosen).* A pack set whose code will not load is a set no run can
  be made from, and `econ run` over it is already refused with that same fault and exit code. The verb is
  what an agent and a modder run to learn whether a set loads, so saying nothing would be a false pass. The
  one committed test whose pack said it carried code and carried a text file instead now carries a real
  assembly, which is what that test was about (the load order and the assemblies each pack names).
- *Load the code, but leave a code fault out of the verdict.* Every existing caller keeps its exit code, at
  the price of a run that says "no faults" beside "no fingerprint was taken", and of hiding a fault the next
  run will hit anyway.
**Chosen:** report it. Only where a fingerprint is taken is the code loaded at all, so a host that handed in
no def types validates exactly as it did before.
**To change it later:** the fault list `ContentCommand.Faults` builds; no format and nothing on disk changes.
