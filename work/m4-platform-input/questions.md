# Questions for the owner

One question is waiting on you: Q1, below. Under it are the technical assumptions agents made and carried on
with; you may reverse any of them.

## Q1 (T10, 2026-12-12): What should we do about the automated runs timing out?
**Decision:** The shared machines run out of time on a few checks that build small test projects - give them
more time?
**Why it matters:** It has been failing on your main line since before this work, so the automated runs can
never go green and a real break would hide among the timeouts.
**Choices:**
- **Give those checks more time** (recommended): They only run out of time on the slow shared machines;
  waiting longer there costs a few minutes of run time and changes nothing else.
- **Leave it as it is**: The runs stay red for most changes, yours and ours, and nothing can tell you when
  something is truly broken.
- **Run the slowest of them only on this PC**: The automated runs go green, but a mistake in those checks is
  caught only when someone runs the checks here.
**Recommendation:** Nothing is wrong with the engine: the same checks pass on this PC every time. Only the
time they are given is too short for machines shared with everybody else.
**Question:** Should the quality tests that shell out to a build or to the gate get a longer timeout on CI
(and if so, by time or by a CI-aware multiplier), or should they be narrowed to run outside the hosted
Windows job?
**Context:** `check (windows-latest)` has been red on `main` since before this goal: run 48952030135 at
`main`'s head (bbc30f8c, "Merge PR #31") is `RED in 1,381.8s` with
`Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted(a constant added
to EngineInfo): System.TimeoutException : pwsh -NoProfile -File ...scripts/check.ps1 was stopped after
00:05:00`, and `compare-trails` then fails only because the Windows trail never arrives ("Expected 4 trail
files, 3 arrived"). This branch's head (606c973, run 48954372212) is the same picture: `RED in 1,566.8s`, four
`System.TimeoutException`s - that one plus three fixture builds stopped after `00:01:00`
(`Build_OfAProjectWithNoTierAndTheSameSource_Succeeds`,
`Build_OfATierLProjectCallingASimBannedSymbol_FailsWithOnlyRS0030NamingTheSymbol`,
`Build_OfAProjectWithTheReferenceItsTierNeeds_Succeeds("L",True)`). Which of them run out of time varies by
run: the branch's previous head (91e5ab3, run 48947328182) timed out on two, a different pair, in 1,559.2s.
The timeouts are `FixtureProject.BuildTimeout` (`tests/Economicon.Quality.Tests/FixtureProject.cs:9`, 1
minute) and `RepoCopy.CheckTimeout` (`tests/Economicon.Quality.Tests/RepoCopy.cs:14`, 5 minutes), thrown from
`Command.RunAsync` (`tests/Economicon.Quality.Tests/Command.cs:29`). The same suite is green locally in the
full gate (622.4s, this session) and on the hosted Linux and macOS jobs, so this is the two-core Windows
runner being too slow for the clock those two constants give, not a defect in the code under test. T10's own
change does not cause it and does not make it worse: total test time moved by 7s (1,559.2s to 1,566.8s)
between the two branch heads, and `main` shows the same failure without any of this goal's code.
**Options:** (a) Raise the two timeouts on CI only (read a multiplier from an environment variable the
workflow sets, default 1): the failures are a clock, not behaviour, and every other system already passes;
the cost is that a genuine hang in those tests takes longer to surface. (b) Raise them everywhere: one
constant each, nothing CI-specific to maintain, but a hang on this PC also takes minutes to report. (c)
Exclude the shell-out quality tests from the hosted Windows job (a filter in the workflow): the run goes
green immediately, but Windows is the system the owner ships on, and the tests that check the gate itself
would then never run on it. Raising a timeout is loosening a check, which is the owner's call, so this is
parked rather than assumed.
**Added after adversary round 2 (2026-12-12):** the Linux job joined in, once, at the branch head the review
ran on (08561f2, run 48957727046): `RED in 1,395.7s` with one
`HashTrail_WrittenByTwoProcesses_IsTheSameBytes: System.TimeoutException : dotnet ... econ.dll hash-trail
engine --out ... was stopped after 00:00:30`. That is a **third** constant, `Command.RunAsync`'s own
30-second default (`tests/Economicon.Quality.Tests/Command.cs:29`), not `FixtureProject.BuildTimeout` or
`RepoCopy.CheckTimeout`. It is the same clock and not something this goal broke: ubuntu is green on `main`
(runs 48952030135, 48945247634, 48920359056) and green at the two previous heads of this branch (48954372212
at 606c973, 48947328182 at 91e5ab3), and 08561f2 differs from 1bc7bdf only in `status.md`'s three lines of
prose - no code, no test and no setting changed between them. So whichever option is chosen should cover all
three constants (the shell-out default included) and hold for the Linux and macOS jobs as well as Windows.
Also worth weighing: this goal added two test projects to the fast tier and one 2-minute `dotnet build` of
econ to the slow tier (`DesktopOnlySdlRuntimesTests`), so the margin those constants have on a hosted runner
is thinner than before even though the failures predate the goal.
**Answer:** Settled, recorded by the orchestrator with the owner's OK on 2026-12-14: the first option. Child-process timeouts in these tests scale by a CI-only multiplier (`ECONOMICON_CI_TIMEOUT_SCALE`, 9254db7, merged in eeffc3a); the quality tests also run on their own after the rest (d9b99b6).

## A1 (planning, 2026-12-09): Most steps are marked as waiting until the graphics groundwork lands
**Question:** Should the tasks that need `Economicon.Platform` be marked blocked now, or left open for the
session that picks them to discover?
**Options:** (a) Mark T2 to T6 `blocked_by "waits on m4-gpu-spike reaching main"` now: `main` has no
`src/Economicon.Platform` (`git ls-tree origin/main src/`), so the fact is already known and `status.md`
reads honestly from the first day; the cost is that the autopilot stops at T1 until a session clears the
field. (b) Leave `blocked_by` null and let each session merge `origin/main` and mark it blocked if the
project is not there (the literal flow of goal.md *Approach* 0); the cost is a session that starts, finds
nothing to build and stops anyway.
**Chosen:** (a). `m4-gpu-spike` has all eleven tasks passing and reads "In the second and last review pass
before it comes to you" (`work/m4-gpu-spike/status.md` on its branch), so the wait should be short, and T1
can be worked meanwhile. Each blocked task's notes say to merge `origin/main` first and clear `blocked_by`
once `src/Economicon.Platform/App.cs` is there, so no session has to be told again.
**To change it later:** set `blocked_by` to null on T2 to T6; nothing else in the plan depends on it.

## A2 (planning, 2026-12-09): Which other goals the last three steps wait for
**Question:** Which M2 and M3 children deliver what the binding, mod and command tasks need?
**Options:** The M3 epic's *Breakdown* (`work/m3-content-data-mods/goal.md`) splits content across eight
children: `m3-content-packs` brings packs, the layered file lookup and load order; `m3-defs-binding` the def
registry, binding to typed records and field-level errors with pack, file and line; `m3-inheritance-patching`
add, replace, patch and remove across packs in load order, which is what a data mod changing a binding uses.
The M2 epic's *Breakdown* (`work/m2-commands-persistence/goal.md`) puts command types, the queue by target
tick and validation in `m2-commands-events`, and the loopback transport with the one-player session applying
commands at the next tick in `m2-play-sessions`.
**Chosen:** T7 waits on `m3-content-packs` and `m3-defs-binding`; T8 on `m3-inheritance-patching` (a
different child than T7's, because patching across packs is what the mod test needs); T9 on
`m2-commands-events` and `m2-play-sessions`. goal.md asks for the epics' own folder names in blocked reasons.
**To change it later:** edit the `blocked_by` text of the three tasks. If what those children ship differs
from what the epics expect, the tasks follow what shipped (goal.md *Risks and unknowns*).

## A3 (T2, 2026-12-09): The window and input tests live in a test project of their own
**Question:** Where do the window, pump and input tests live, when the existing platform test project is
left out of the macOS build server's gate?
**Options:** (a) A second test project for them, `tests/Economicon.Platform.WindowAndInput.Tests`, which
creates no GPU device and is in the macOS filter. The repo already has two projects split off for a host
condition of their own (`Economicon.Cli.UnoptimisedBuild.Tests`,
`Economicon.Testing.BackgroundCollection.Tests`), and this one needs two: no GPU device, and background
collection off for the allocation test. Nothing existing moves. (b) Move the two GPU-device fixtures out of
`Economicon.Platform.Tests` instead and keep the plain name for the window and input tests. The better name in
the end, but it renames thirteen passing tests, which the gate lists for review, and costs this task's time
for nothing the owner can see. (c) Put them in `Economicon.Platform.Tests` and add that project to the macOS
filter: its GPU-device fixtures would then fail there, which is why the filter exists.
**Chosen:** (a). `CLAUDE.md`'s layout line says one test project per source project; this is the third
exception to it, each for a host the test has to run in rather than for a source project. The window and input
tests have to run on all three build servers with none skipped (goal.md *Done when*), which is only possible
in a project the macOS gate checks.
**To change it later:** the files move to `tests/Economicon.Platform.Tests` once something else moves that
project's GPU-device fixtures out; the solution, the macOS filter and the namespace change with them.

## A4 (T2, 2026-12-09): The window-on-screen test runs everywhere and asserts what the display allows
**Question:** How does the one test that needs a display run on three build servers that have none?
**Options:** (a) Run it everywhere and let it assert, against the video driver in use, whether the keyboard
was taken: SDL hands a shown window the keyboard itself where the driver has no window manager
(`SDL_video.c:3462-3468`), so the build servers assert that, and a PC with a display asserts the opposite -
nothing is skipped and every system checks something true. (b) Mark it `[Explicit]` and have the owner run it
by name. Measured and rejected: the gate counts a test that did not run as a failure
(`scripts/check.ps1:119`), so the repo went red. (c) Leave the window on screen untested and trust the hidden
window. Then the parts only a real display exercises - the system's own video driver, a real display scale,
showing a window without stealing the keyboard - would never run at all.
**Chosen:** (a), with the owner's run naming the system's driver in SDL's own environment variable. The run on
this PC is in progress.md.
**To change it later:** the test would be split in two, one for each kind of driver, if a system is ever found
where the rule above does not hold.

## A5 (T3, 2026-12-10): Controls follow where a key sits, not the letter printed on it
**Question:** Does the engine identify a key by its place on the keyboard, by the symbol the layout prints on
it, or by both?
**Options:** (a) The place on the keyboard alone. SDL's own "Best keyboard practices" puts a game's controls
here: the same three keys are "WASD" on a US keyboard, "ZQSD" on a French one and "てちとし" on a Japanese
one, so a binding saved by place keeps the player's controls under the same fingers whatever keyboard or
layout they use. Showing the player the symbol on their own key is a second step, read on demand and never per
frame. (b) Both identities in every frame's state: twice the sets to clear and fill a frame, twice the width
in the input state's JSON, and a binding def would have to say which of the two it means - a modder-facing
choice, and goal.md asks for that shape to stay small. Nothing in this goal reads the layout key.
(c) The layout key alone: a binding saved as "W" moves to a different physical key the moment the player
switches layout, which is the failure SDL's document opens with.
**Chosen:** (a). `Key` mirrors the USB keyboard usage page, each member's value equal to the scancode, so no
translation table exists to go wrong; the mirror stops at the end of that page, because everything above it is
media, browser and phone keys that goal.md puts out of scope. Keys outside the page are in no set at all. The
record with the sources is in progress.md, T3.
**To change it later:** adding the layout key would be a second set of members on the input state and a field
on T7's binding def; the physical identity already stored would keep working, so it is an addition rather than
a change. Going the other way - dropping the physical identity - would invalidate every binding already saved.

## A6 (T3, 2026-12-10): The mouse is reported in the window's own units, not in pixels
**Question:** In which units does the frame's input state report the mouse position and its movement, and
where does the display scale come in?
**Options:** (a) The window's own units, which is what the system reports in the events and the same units
`Window.Width` already uses, so no conversion happens in the pump and the two line up directly. A caller
wanting pixels multiplies by the window's pixel density (`WidthInPixels / Width`), which is one
multiplication and is said on the member. (b) Pixels, converted in the pump: SDL's high-DPI document
explicitly forbids the only conversion available per event ("Do not attempt to calculate the pixel size
manually... subtle rounding errors"), so the pump would hand back numbers that do not line up with the
window's own pixel size.
**Chosen:** (a), in floats, as separate numbers rather than a vector type. The display scale is not the factor
between the mouse and a pixel: on Windows a scaled window has pixel density 1 and display scale 2, on macOS
the same window has both at 2. The scale says how large to draw; the pixel density says where a pixel is.
Sources and the macOS/Windows table are in progress.md, T3.
**To change it later:** a pixel pair on the input state, or a pixel density on the window, would be an
addition; the units already reported would not change.

## A7 (T4, 2026-12-10): The engine looks for gamepads only when whoever builds the game asks it to
**Question:** Should the engine always look for the machine's gamepads when it starts, or only when asked?
**Options:** (a) Only when asked. Measured on this PC: finding the machine's devices takes 1,193.9 ms with no
pad plugged in at all, against 0.6 ms for the window side. Work that never reads a pad - every one of the
engine's own tests but two, the command-line tools, anything that only draws - would pay that second for
nothing, and the developer's own check would grow by about twelve seconds. The cost of asking is that a game
whose author forgets to ask sees no pad; a test that forgets is told so at once, because a pretend pad cannot
be plugged in under such a start. (b) Always. Nothing to forget, and a pad works the moment a game asks for
input, at a second added to every start and about twelve seconds added to the developer's check.
**Chosen:** (a). The second is paid by whoever wants pads, which for a real game is once at startup while it
is loading anyway, and the game that wants them is the one place that is written and tested carefully. The
piece that reads input states it plainly, and plugging a pretend pad in under a start that reads none is
refused with a message saying why.
**To change it later:** one word in the engine's start, and the two places that ask for pads today stop
needing to ask. Nothing a game or a mod writes would have to change.

## A8 (T5, 2026-12-10): The frame's state is written as JSON by hand, in the shape the engine's reports use
**Question:** Should a frame's input state be serialized by a source-generated `System.Text.Json` serializer
or written field by field with `Utf8JsonWriter`, as the engine's other reports are?
**Options:** (a) By hand with `Utf8JsonWriter`, which Microsoft calls "a high-performance API for forward-only,
non-cached writing of UTF-8 encoded JSON text" and which writes without indentation unless `JsonWriterOptions`
asks for it (learn.microsoft.com, `Utf8JsonWriter`, read this session). It is what `MetricJson`,
`FieldImageJson` and `econ`'s own reports already do, so there is one way reports are written; it also lets
the state be written without inventing a parallel set of records, because the state is one object the pump
rewrites and has no shape a serializer could walk (its keys live in a bitset, its pads in an array with a
count). (b) Source generation: a `partial class ... : JsonSerializerContext` with a `[JsonSerializable]`
attribute per type (learn.microsoft.com, source generation, read this session), which is the AOT-safe way to
use `JsonSerializer` - the same page says reflection "can break Native AOT apps". It would need a record per
part of the state built fresh on every call, which is allocation on a path meant to be asked for while a game
runs, and it would put the JSON's shape in attributes rather than in one readable method.
**Chosen:** (a). `InputStateJson.Write(InputState, Stream)`, one compact line, with the sets of keys and
buttons as arrays of names and each stick and trigger by name. Nothing is written unless a caller asks, which
the allocation test holds: a frame reads 0 bytes, and the same frame with a `Write` reads more.
**To change it later:** the shape is read by whatever shows it (a frame report, the control API) and by tests;
moving to source generation would mean records for every part and would change nothing a caller sees.

## A9 (T5, 2026-12-10): Window and gamepad events are ordinary log lines; key and mouse events sit below debug
**Question:** Which level do the window and device lines carry, and which level do the key and mouse lines
carry so that they are off unless a host asks for them?
**Options:** (a) Window created, resized, rescaled, focused and asked to close, and a gamepad plugged in or
pulled out, at information, which Microsoft describes as logs that "track the general flow of the
application" and "should have long-term value"; every key and mouse event at trace, which the same
documentation calls "the most detailed messages", "disabled by default and should never be enabled in a
production environment" (learn.microsoft.com, `LogLevel` and the logging guide, both read this session). A
host turns them on by making its log at that level, which the log already takes; nothing new switches them.
(b) Key and mouse events at debug, which Microsoft describes as "for debugging and development" and does not
call disabled by default: a host running at debug for its own work would get a line per mouse motion it never
asked for. (c) A flag of the engine's own beside the log's level, which would be a second switch for the same
thing and a setting a host could contradict.
**Chosen:** (a). The level is read once when the pump is made, so a frame that is not writing those lines
does not even look up a key's name, and the allocation test reads exactly 0 bytes with them off and on.
**To change it later:** the level is one constant and the lines' own attributes; a host's log would have to be
made at whatever level replaced it.

## A10 (T7, 2026-12-10): A saved binding says what it acts on, which device it is on and which control
**Question:** What shape does a binding written in data have, when a mod has to read, change and remove one?
**Options:** (a) Three things, all required: what it does, which device, which control - "jump", "keyboard",
"Space". Every binding reads the same way, a rebinding changes one value, and a binding that forgets one of
the three is refused with the line it is written on, by the content loader itself. (b) One line per kind of
device, each optional ("key": "Space"). Then nothing but the action could be required, a binding could name
two controls at once, and moving a binding from a key to a gamepad button means taking one line out and
putting another in rather than changing a value. (c) One string for the whole thing, as Unity does, naming
the device and the control in one path. Shortest to write, and the engine could then only say which string
is wrong rather than which part of it; it also asks a modder to learn a small syntax.
**Chosen:** (a). Both engines looked at keep the device and the control apart - Godot in the kind of event it
stores, Unity in the first part of its path - and with two separate values every mistake points at the value
that is wrong, which is what this engine promises about a bad pack. The decision record with the sources is
in progress.md, T7.
**To change it later:** the shape is what mods ship, so changing it after mods exist would break them. Before
that it is one record of three fields, the reader that turns it into a binding, and whatever packs exist.

## A11 (T7, 2026-12-10): A control is written by the name the engine already shows for it
**Question:** Which spelling does a binding use for a key, a mouse button, a gamepad button or a stick?
**Options:** (a) The name the engine already writes everywhere else - in its log lines and in the frame's
input readout an agent reads - so `W`, `LeftShift`, `Left`, `South`, `LeftX`, spelled exactly. One name for
one control across the whole engine: whoever reads what just happened can copy the name straight into a
binding. (b) Lower case with hyphens (`left-shift`), which looks more like the rest of the data files but
needs a second naming of every key and a translation in the head of anyone reading the first one.
(c) Accept any capitalisation, as Unity does. Easier to write and worse to read: two packs would spell one
key two ways and a comparison of two players' bindings would show differences that are not ones.
**Chosen:** (a). A control the engine does not name cannot be bound, and the message says so with an example.
**To change it later:** a second spelling could be accepted beside the first without breaking a pack; taking
the first away would break every pack already written.

## A12 (T7, 2026-12-10): A stick or trigger reports how far it is pushed and never counts as held down
**Question:** When an action is bound to a stick or a trigger, is it ever "down"?
**Options:** (a) No: it reports how far it is pushed, and nothing more. How far a stick must move before it
counts is the same question as a dead zone, which this goal already leaves to whoever builds the game
(T4's record), and it differs by game and by stick. A key or button bound to the same kind of action reports
all the way pushed while it is down, so a game can treat the two the same. (b) Pick a point in the engine at
which a stick counts as down. Every game would then live with the engine's number, and a game wanting
another would have to undo it.
**Chosen:** (a).
**To change it later:** a game could pass its own point in, or declare it in data once tunables exist; the
number reported today would not change, so it is an addition.

## A13 (T7, 2026-12-10): Two keys can do the same thing, and the second one does not start it again
**Question:** What does an action do when several keys or buttons are bound to it?
**Options:** (a) The action is on while any of them is down; it *starts* only if it was off the moment
before, so pressing a second key while the first is held starts nothing; and it *stops* only when nothing
bound to it is still down, so letting one of two keys go leaves it on. A key pressed and let go inside one
picture still counts as both, as a key itself does. (b) Report every press and every release as the action's
own. Simpler to write, and a game listening for "the player just did this" would hear it twice when a player
holds two keys at once.
**Chosen:** (a); both engines looked at allow several keys on one action, and this is what a game expects of
them. Two tests hold it and were seen to fail without the rule.
**To change it later:** two lines of the engine's own code; nothing a pack or a mod writes would change.

## A14 (T9, 2026-12-11): A key gives a command through a line the game wires, not through the engine knowing the game
**Question:** Where does the step from "the player pressed this" to "the game is told to do this" live, so
that the part of the engine that reads the keyboard still knows nothing about the world?
**Options:** (a) In the input half of the engine, with the one line out to the game wired by whoever builds
the game. The engine holds the list - this action gives this order, carrying these numbers - and walks it
once a picture; where the order goes is handed in. The input half then names no part of the world at all, and
a mod reaches the same list the engine does, which is what makes a feature finished here. Unity does the same
split: the part that reads the device writes orders into a buffer, and the part that runs the world "must
rely only on the commands present in" it, never on the device. Factorio names the same funnel: all that
travels is the player's actions, and they "are never ignored, they are only delayed". (b) Leave it to
whoever builds the game. Nothing new to learn, but then every game and every mod writes the same few lines
again, and a mod cannot reach what a game keeps to itself. (c) A new piece of the engine above both halves.
Tidy, but that piece belongs to the goal that builds the loop a game runs in, and it would hold one thing.
**Chosen:** (a). Three tests show that a press gives exactly one order, that holding gives no more, and that
the order lands in the world at the picture after; one more shows the line out is shaped exactly like the
only way into the world, so nothing else can be reached through it.
**To change it later:** the list and its one walk are a single file of the engine; a game or a mod that had
mapped its actions would keep its mapping and move the call.

## A15 (T9, 2026-12-11): A press gives one order; holding the key gives no more
**Question:** Does an action bound to a key keep giving its order while the key is down?
**Options:** (a) No: an order is given once, when the key goes down. A key pressed and let go inside one
picture still gives it. This is what a player means by pressing a button, and what the world's own records
show: one order, at one moment, in one turn. (b) Give it again every picture the key is held. A key held for
a second would then send a hundred and forty-four orders a second to be agreed with every other player,
which is what the orders of a turn are for and not what they can carry.
**Chosen:** (a). Both rules were seen to fail without it.
**To change it later:** one value read in one line, and a game that wanted the other behaviour could ask for
it beside the first rather than instead of it.
