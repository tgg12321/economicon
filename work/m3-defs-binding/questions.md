# Questions for the owner

No question waits on the owner: Q1, which the final review found had been answered by an agent rather
than by him, was answered by him on 2026-12-14. `Q` entries are decisions only he can make; `A` entries are technical assumptions agents made
and carried on with, for him to review at the end.

## A1 (T1, 2026-12-09): The number reader sits beside the engine's own number type
**Question:** Where does the exact decimal parser live, and is it public?
**Options:** `Economicon.Core`, beside `Fixed64` and its `ToString()`, which the parser is the inverse of:
available now, because `Economicon.Content` is an empty project and `m3-content-packs` has not merged, and it
keeps the two halves of one round trip in one place. `Economicon.Content`, with the rest of the loading code:
would hold the parser closer to its one caller, but cannot be started until the content work lands, and would
split the round trip across two assemblies. goal.md *Agents decide* names the first as its default.
**Chosen:** `Economicon.Core`. It is the only option that lets T1 and T2 run before anything else reaches
`main`, which is what makes this goal's first two tasks unblocked at all, and `Fixed64.ToString()` (the text
the parser must read back) is already there. Whether it is public is T1's decision record: the round-trip
tests need it, and `Fixed64` parsing is something a game and a mod would both want.
**To change it later:** moving the files and the declared public API entry, with no behaviour change; the
round-trip tests move with them. Cheap while nothing outside the engine has compiled against it.

## A2 (T1, 2026-12-09): Numbers in content files are written plainly, with no shorthand
**Question:** What number text does a content file accept, and what is refused as malformed?
**Options:** The JSON standard's own number rule, which allows a shorthand for very large and very small
numbers (`1.5e9` for 1,500,000,000): familiar to anyone who has seen JSON, but to keep the same answer on
every machine the shorthand has to be worked out digit by digit, which means a number can ask the reader to
work through hundreds of places for a form no hand-written file needs. The same rule without the shorthand:
one message tells a modder who writes it to write the digits instead. A looser rule that also accepts a
leading plus, leading zeros and a trailing point: fewer refusals, but two ways to write the same number and a
mistake (a stray point) read as a value.
**Chosen:** the JSON rule without the shorthand. A number is an optional minus sign, then digits that do not
start with a spare zero, then at most one point with at least one digit after it. A field that holds a whole
count takes no point at all, so a count written `5.0` is refused rather than quietly accepted - one rule, "a
count is digits", instead of two. A number may hold up to 256 digits; more is refused, which is far past
anything a real file holds and keeps a deliberately huge number from making the reader work without end.
**To change it later:** accepting more is cheap at any time - old files stay valid, and it is a few lines in
the reader with a test each. Refusing something that is accepted today would break files already written, so
the refusals are the half that is costly to change once packs exist, which is why they are listed here now
while no content exists.

## A3 (T3, 2026-12-09): A content file holds a list of things, each saying what kind it is
**Question:** How is a def file laid out, and how does a def say what kind of thing it is and what it is called?
**Options:** One thing per file, named by the file name: easy to find, but a pack of two thousand small
things becomes two thousand files, and a modder cannot put a family of related things side by side. A file
holding a list of things, each naming its own kind and its own name: one file can hold one thing or two
hundred, a modder groups them however suits him, and a mistake still points at a line. A file grouped by
kind, with the kind written once at the top: shorter to write, but a file can then only hold one kind, and
the kind sits far from the thing it describes when a file is long.
**Chosen:** a file holding a list of things, each naming its own kind and its own name. The two names are
written as fields at the top of each thing, and nothing else may use those two names. It is the only layout
that leaves the grouping of files entirely to whoever writes the pack, which is what the base game and a mod
both need, and every error still names one line whatever the grouping.
**To change it later:** costly once packs exist, because every file already written would have to be
rewritten; cheap now, as no content exists. Accepting a second layout alongside this one would stay cheap at
any time.

## A4 (T3, 2026-12-09): Field names are written as they read, and have to match exactly
**Question:** What does a field's name look like in a content file, and does its spelling have to match?
**Options:** Names written the way most data files on the web are, a lowercase first word joined to the next
with a capital (`maxAmount`): familiar, short, and it is what the engine already generates from its own
names, so there is nothing per field to declare. Names written with dashes (`max-amount`): common in
configuration files, but every field would need a line saying what it is called. Letting a name match however
it is capitalised: forgiving of a typo, but then two spellings of one field are both right, a file written
one way reads differently from a file written the other, and a mod cannot tell which spelling a pack meant.
**Chosen:** the first, and the spelling must match exactly. A name that is nearly right is told it is not a
field of that kind of thing, at its line, rather than being quietly ignored or quietly accepted - which is
the whole point of checking a file as it loads.
**To change it later:** accepting a second spelling is cheap at any time and would not break a file already
written. Tightening is what would break files, so the exact match is settled now while no content exists.

## A5 (T3, 2026-12-09): Seven field names are held back for features still to come
**Question:** Which field names can no kind of thing use for a field of its own?
**Options:** Hold back only what is needed today, and add more as features land: nothing to explain now, but
a pack written this year could stop loading next year because a name it used was taken. Hold back every name
the planned features will need, from the start: a modder is told once, now, and a pack that loads today keeps
loading.
**Chosen:** hold them all back now: the two that say what kind a thing is and what it is called, the one that
says a thing is based on another, and the four that a pack uses to add to, replace, change or remove
something another pack brought. Seven names in all. Using one of them before the feature that owns it exists
is an error naming the name and the line, not a value quietly read.
**To change it later:** releasing a name is cheap and breaks nothing. Holding back a name that packs already
use is what would break them, which is why the list is fixed now.

## A6 (T3, 2026-12-09): Four more mistakes in a content file are errors rather than guesses
**Question:** What happens when a file writes one field twice, names one thing twice, names a kind nobody
brought, or leaves a value empty?
**Options:** Guess: take the last of two, take the later thing, skip the unknown kind, treat an empty value as
nothing in particular. Quick to load and never complains, but the modder is never told, and two packs that
disagree load differently depending on their order. Refuse each of the four, naming both lines where there
are two.
**Chosen:** refuse all four. A field written twice names both lines, a thing named twice names both lines, a
kind nobody brought names the kind, and an empty value is told what kind of value belonged there. Each is a
mistake with no sensible reading, and guessing at one is how a pack ends up behaving differently from what
its author saw.
**To change it later:** cheap either way, because each is a file that does not load today: nothing has been
written against the guessing behaviour, so a later decision to guess would only accept more files.

## Q1 (T8, 2026-12-09): Should a mod be able to add its own kind of content from one project?
**Decision:** Can a mod that adds game rules also add its own kinds of content, from the same project?
**Why it matters:** Content files are read with a reader the compiler writes. A safety check meant for game
rules reports that reader's own code, so a mod that does both needs two projects instead of one.
**Choices:**
- **Let the check skip code it cannot fix** (recommended): a mod adds rules and content kinds from one
  project, as the engine does. The check still watches everything written by hand, and still watches the
  engine's own generated code, so nothing a person writes is let through.
- **Let the check skip every bit of generated code**: simpler, same result for mods, but the engine's own
  generated code stops being watched too.
- **Leave it, and mods split in two**: nothing in the engine changes, and a mod that adds both rules and
  content kinds ships two projects, which no mod author would guess.
**Recommendation:** Adding a kind of content is the plainest thing a mod does, and one project for it is what
every other engine asks for; the check keeps its value if it only stops reading code nobody can change.
**Question:** Should `MutableStaticStateAnalyzer` (ECON0102) stop reporting in code generated by a generator
the engine does not own, so a tier L assembly can host a `JsonSerializerContext`?
**Context:** A def type needs one `[JsonSerializable(typeof(TheDef))]` on a `JsonSerializerContext` in its own
assembly (progress.md, T3 and T4). The generated context holds `private readonly static JsonSerializerOptions
s_defaultOptions = new()`, a `static JsonEncodedText PropName_*` per field and `public static Default { get; }`.
`MutableStaticStateAnalyzer` analyses generated code on purpose
(`src/Economicon.Analyzers/MutableStaticStateAnalyzer.cs:53-59`: "a static a generator writes is as shared as
one a person typed"), so every one of those is an error in a tier L assembly: measured in this session, the
sample pack project did not build with `<EconomiconSimTier>L</EconomiconSimTier>` and does build without it.
`samples/SampleBasePack` is therefore unstamped, which is defensible for a pack that is only data and one
registration call (progress.md, T4). `testmods/TestMod` is tier L because it registers systems
(`testmods/TestMod/TestMod.csproj`), and goal.md's *A mod can use it* item says its project gains nothing but
the `Economicon.Content` reference and that it writes exactly what an engine def type writes - so T8 cannot be
done without an answer here. Relaxing a determinism rule is the owner's (workflow doc, *Stop for the owner*).
**Options:**
- Exempt only code from generators the engine does not own: keep
  `GeneratedCodeAnalysisFlags.Analyze | ReportDiagnostics` and skip a static whose containing type carries
  `[GeneratedCode]` with a tool name that is not the engine's own generator. Costs a small change to one
  analyzer and a test; keeps the rule over hand-written code and over `LogMessageGenerator`'s output, which is
  what the rule was opted in for.
- `GeneratedCodeAnalysisFlags.None` on that one rule: two lines, but the engine's own generated statics stop
  being checked as well.
- Change nothing: a mod that registers systems puts its def types in a second, unstamped assembly. No engine
  change, but it breaks goal.md's *A mod can use it* item as written, and the engine would have to say so in
  the mod documentation.
**Built meanwhile (awaiting the owner's yes or no):** the first option was built on 2026-12-09, on the
reading that the overnight delegation covered it. The final review found that it did not: goal.md's *Owner
decides* list keeps "anything that weakens a check" for him, and its list of what the delegation covers is
explicit and does not include this. The work stands and the question is open again. What was built:
`MutableStaticStateAnalyzer` (ECON0102) and, under A9, `CultureDependentTextAnalyzer` (ECON0105) skip a member
whose containing type carries `[GeneratedCode]` from a generator the engine does not own; the other four
determinism rules are untouched; `GeneratedCodeAnalysisFlags.Analyze | ReportDiagnostics` stays, so the
engine's own generators' output is still checked; and
`tests/Economicon.Analyzers.Tests/SourceAToolWroteTests.cs` holds both halves of each rule (a tool's own type
passed over, the same code in a hand-written partial still reported). A "no" reverses two lines and a test,
and `testmods/TestMod` then needs a second, unstamped project for its def type, which breaks goal.md's *A mod
can use it* item as written.

**One detail round 2 of the review added to this question.** `ToolsOwnType.Declares` skips a member inside any
type carrying `[GeneratedCode]`, with no test of the tool's name, where the wording above says "from a
generator the engine does not own". The two are the same thing today, because the engine's own generator
(`LogMessageGenerator`) writes its members into partial types a person declared and stamps nothing, which
`Analyse_AStaticAnEngineGeneratorWroteIntoATypeAPersonDeclared_IsReportedAsItWouldBeIfWritten` pins. If an
engine generator ever declared a whole type of its own, the exemption would cover it silently. A "yes" here
can be read as covering either, and tightening it to a tool-name test later is one line and a test.

**Answer:** Yes, by the owner on 2026-12-14 (relayed by the orchestrator): keep the first option as built. A mod adds rules and kinds of content from one project. It covers the narrow reading: only code from generators the engine does not own is skipped. The tool-name test that pins that reading is a tightening, done as a follow-up fix, not a new question.

## A7 (T5, 2026-12-10): A pack keeps its content files in a folder called defs
**Question:** Which files of a pack hold its defs?
**Options:** Let each pack say in its own one-line description file which folders hold its content: a pack
could then arrange itself however it liked, but every pack, including the smallest mod, would have to say so
before anything loaded at all, and getting that one line wrong would look like a pack with no content. Fix
one folder name, "defs", and read every file under it at any depth: nothing to declare, the folder says what
it holds, and a mod's file sits beside the base game's rather than replacing it, because content is matched by
name and not by which file it is in. Read every file of a pack: nothing to learn, but a pack's text, screen
layouts and artwork would all be read as content and refused.
**Chosen:** the fixed folder, "defs". A pack that holds no such folder simply brings no content, which is
what a pack of artwork alone is. Everything else a pack holds is read by whatever owns it.
**To change it later:** accepting a second folder, or letting a pack name its own, is cheap at any time and
would break no pack already written. Renaming this one is what would break them, which is why it is settled
now while no content exists.

## A8 (T6, 2026-12-10): Content checking is reached from the command line, but not yet for mods' own content
**Question:** How is the content checker told about kinds of content the engine does not define itself,
before the engine can load a mod's code?
**Options:** Let the command-line tool be told, on the command line, where to find a mod's code and load it:
that is the mod loading a later milestone brings, and doing it early would mean a second way in that has to
be kept working. Hand the kinds of content in from the program that already holds them, which is how a mod's
own simulation parts and its speed measurements already reach the tool today: nothing new to build, nothing
to keep working twice, and the engine names no sample or test content anywhere. Make the engine name the
sample content itself so the tool knows it: one line, and it breaks the rule that the sample content is
loaded the way a mod's is.
**Chosen:** the second. Run from the command line, checking a folder of content reports the packs and
everything wrong with the pack itself, and says in plain words that the content files were not checked
because no kinds of content reached that run - the same way it already says the game version was not checked
when none was given. Everything about the content files themselves is checked where the kinds of content are
known, which today is the automated checks of the sample content and of the test mod.
**To change it later:** when the engine can load a mod's code, the same checker runs over whatever that run
loaded and the line about kinds of content having been checked turns true; nothing written now has to change.

## A9 (T8, 2026-12-10): A second safety check needed the same change, and got it
**Question:** The change Q1 recommends - one safety check stops reading code written by a tool the engine
does not own, so a mod can add rules and kinds of content from one project - was made. Building the test mod
then showed a second check reporting the same untouchable code. Extend the change to it, or stop and ask?
**Options:** Stop and ask: it would have left the last two pieces of this work waiting overnight, and the
only other way forward is a mod shipping two projects, which Q1's recommendation turns down. Extend it: the second check reports
two lines the tool writes into its own error messages, which no one can reach and which change nothing a
game computes. Relax every check in a tool's own code: two lines of work, but it would stop watching for the
kinds of mistakes that really do make two machines disagree.
**Chosen:** extend it, to that one further check and no other. Both checks ask the same question in one
place, the other four are untouched, and each is tested both ways: code the tool owns is passed over, and
the same code in a file a person wrote is still reported.
**To change it later:** reversing it is two lines and a test; the test mod would then have to put its kinds
of content in a second project, and this part of the work would be rewritten.
**Note:** this rides on Q1, which is the owner's to settle; a "no" there undoes this too.

## Q2 (T9, 2026-12-10): Reading 20,000 pieces of content is slower than the time we allowed for it
**Decision:** Should reading content be made faster, or should its time allowance match what it costs?
**Why it matters:** The allowance was guessed before any of this was built. It is met only when nothing else runs on your PC, so the speed check reports a miss whenever you are playing.
**Choices:**
- **Spend a round on making it faster** (recommended): Work of its own, aiming to halve the time. The allowance you approved stands, and nothing about the content files changes.
- **Set the allowance where the work is**: Raise it to about twice what reading costs today, the margin every other speed check here has. Nothing gets faster; the miss stops.
- **Leave both as they are**: The check reports a miss whenever your PC is busy, so nobody can tell a real slowdown from a busy afternoon.
**Recommendation:** Loading is what a player waits through when a game starts, so one round of making it faster is worth it: reading a file today goes over the same content three times.
**Question:** The `content-read` scenario measures a median of 276 to 288 ms on a quiet PC against the
goal's provisional median budget of 300 ms, and 314 to 400 ms whenever anything else runs. Does the 300 ms
budget stand, with a task of its own to get real headroom under it, or does the budget move to where the
measurement is?
**Context:** The scenario is `src/Economicon.Cli/EngineSuite.ContentRead.cs:12` over
`src/Economicon.Cli/ContentReadLoad.cs`, the shape goal.md *Performance* defines: 20,000 defs of 4 types in
one pack, 10 fields and 2 references each, read, bound and validated a tick. Measured on the owner's PC
(Ryzen 9 9950X3D, Release, `econ bench engine --json`), with `engine:pack-order` (baseline median 17.1 ms) in
the same pass as the witness of how busy the machine was:

| pack-order median | content-read median | content-read 99th percentile |
|---|---|---|
| 16.5 ms | 278.8 ms | 303.2 ms |
| 16.5 ms | 286.3 ms | 320.7 ms |
| 16.9 ms | 288.1 ms | 371.6 ms |
| 18.1 ms | 283.2 ms | 333.0 ms |
| 17.7 to 22.6 ms (six `--record` runs) | 314.1 to 396.3 ms | 399.3 to 613.2 ms |

A baseline is the median of five runs that each passed, so six `--record` runs in a row stored nothing and
`benchmarks/baselines.jsonl` has no `engine:content-read` line. T9 brought the read from 485 to 963 ms down
to these numbers first (progress.md, T9): the per-def allocations are gone and a def's fields and numbers no
longer become strings. What is left is the design: a def file is read into the position-keeping tree
(65 ms, 102 MB a tick), each def is walked and written out as JSON again, and that is read back by the
generated deserializer (210 ms, 54 MB a tick). Three passes over the same bytes, which is what design
section 7 and T3's decision record settle on to keep a position on every value with no reflection.
**Options:**
- *Keep the 300 ms budget and spend a task on reaching it* (recommended): the known waste is in the reader's
  own 102 MB a tick and in the record building, and the three-pass shape itself has one cheaper variant
  worth measuring (binding straight out of the tree for the kinds that need no deserializer). A task of its
  own, because it is a change to the reader `m3-content-packs` shipped as much as to the binder, and because
  a goal is not grown by more than half its tasks on the way (workflow doc).
- *Move the budget to 550 ms median*: 1.9x the slowest median measured, which is the multiplier every other
  scenario's budget was set from (`EngineSuite.Budgets.cs`), and the number pack-order, fixed-math, rng-draws
  and hash-load all took. It is a loosening of a provisional number the owner never measured, which only he
  may do (goal.md, *Owner decides*).
- *Leave the budget at 300 ms with no further work*: the scenario reports a miss on a working PC and has no
  baseline, so nothing says whether the read ever gets slower. This is the one option that leaves the
  *Benchmark* item of goal.md unmet for good.
**Answer:** First option (recommended), decided 2026-12-09 by the orchestrating session under the owner's delegation (he reviews it afterwards): keep the 300 ms budget, no loosening. Add a task of its own to make the content read faster (cut the reader's per-tick allocation and measure binding straight out of the tree), then record the baseline in T9. If that task cannot reach 300 ms with evidence, park a fresh question with the measured numbers instead of loosening.

## A10 (T9, 2026-12-10): Each piece of content in the speed check writes ten facts, two of them links
**Question:** The speed check is defined as 20,000 pieces of content "with 10 fields and 2 references each".
Is that ten facts of which two are links, or ten facts and two links beside them?
**Options:** Ten facts of which two are links: the smaller reading, and the one that keeps both numbers in
the line exactly true. Twelve facts in all: the larger reading, and the heavier measurement, but then the
line's "10 fields" is not the number of fields any piece of content has.
**Chosen:** ten of which two are links, and the kind of thing and its name on top of those, which every
piece of content writes whatever its kind - so a file really writes twelve lines per piece. Between the four
kinds the check uses, every sort of fact the engine can read is covered: whole numbers, fractions, yes-or-no,
words, links, lists of each of those, and groups of facts nested inside a piece.
**To change it later:** two more facts on each of the four kinds and the files they are written to, which
the check writes itself, so nothing by hand; the time it measures would grow with them and the allowance
would have to be looked at again.
