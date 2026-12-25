# Questions for the owner

Nothing is parked: no task is blocked on an answer. The two choices goal.md leaves to the owner are taken with
the placeholders it names and recorded below for his review, as the orchestrator asked (progress.md,
2026-12-25).

## A1 (T4, 2026-12-25): Owner review: the report key is F12 until you say otherwise

**What was chosen:** F12 starts a report, declared as an ordinary binding in an engine pack, so you or a mod can
change it to anything else without touching code.

**Options:** F12 (goal.md's own placeholder); a key with a modifier, which no single press can hit by accident;
a key the game's own pack picks, which would make it different in every game.

**Why this one:** goal.md names F12 as the replaceable placeholder, and it is the key most games use for a
screenshot, so it is where a hand goes.

**What it would cost to change:** one line of data in the engine pack, and the sample's own documentation. No
code.

## A2 (T5, 2026-12-25): Owner review: the note box is a plain field with submit and cancel

**What was chosen:** A plain text box over the middle of the screen with a submit control and a cancel control,
built from layout files in an engine pack, drawn in the engine's own theme.

**Options:** the plain box (goal.md's placeholder); a box with a title, a character counter and a hint; a
corner toast with no controls, submitted by the Enter key alone.

**Why this one:** goal.md names the plain box as the placeholder and says the look is yours to decide; building
it from layout files means changing the look later is data, not code.

**What it would cost to change:** the layout and theme files of the engine's report pack. No code, and a data
mod can already restyle it.

## A3 (T1, 2026-12-25): Owner review: a report you ask for is kept with the crash reports and reads like one

**What was chosen:** A report you ask for goes in the same folder on your PC as a report a crash leaves, under
a name that starts with the word "moment" so the two can never be mixed up, and it is read by the same
commands. The folder itself is still named after crashes, which now reads oddly; nothing else about it changes.

**Options:** keep them together, which is what lets one command list everything there is to look at; a folder
of their own, which would mean two places to look and two sets of housekeeping; a single kind of report that
covers both, which would make every report carry fields that mean nothing for it.

**Why this one:** you asked that an agent find and read these the same way, and everything that makes a crash
report readable - where it goes, how it is named, what it must never carry, and the clearing out of old ones -
already exists. Keeping them together also means the newest twenty of either kind are kept and the rest go,
rather than two piles growing on their own.

**What it would cost to change:** splitting them later is a new folder and a second round of housekeeping, and
every report written before the split stays where it is. Renaming the folder on disk is one line and nothing
else, so it can wait until you have seen it.

**Note is at most 256 characters.** That is all the engine's text box holds, which is about three sentences. A
longer note is refused rather than cut short. Making it longer would mean a bigger kind of text box first.
