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

## A4 (T3, 2026-12-25): A failed picture still leaves you a report of the rest of the moment
**Question:** Does a stage that fails end the whole request, or only cost its own piece of evidence?
**Options:**
- *A failure costs its own piece and the report is still published.* This is what
  `docs/formats/moment-report-file.md` already describes and what T1 and T2 built: a failed capture or a
  failed save leaves `picture`/`save` with `file: null` and `notWritten` saying why, beside a manifest that
  makes the folder a finished report. The moment is still worth the note, the log and whatever else was
  collected.
- *Any failure ends the request as failed and removes the folder.* A literal reading of T3's acceptance
  ("a failed capture ... end the request with a reported failure"). It would throw away a moment's whole
  evidence over one missing picture, and would contradict the format this goal has already published.
**Chosen:** both, split by what the failure costs. A failure of one piece of evidence is named in that
piece's `notWritten` and the report is published (`MomentRequests.Publish`); a failure that costs the report
itself - the folder, or the manifest that says the report is finished - ends the request as
`HowAMomentEnded.Failed` with the stage and the system's own reason, and removes the folder so no listing
counts it. Whatever a half-written picture file left behind is removed with the claim to a picture, so the
manifest never names bytes a reader would find no picture in.
**To change it later:** `MomentRequests.Take` would have to treat `PictureOfTheMoment.NotWritten` and
`SaveOfTheMoment.NotWritten` as failures of the request, and the `picture`/`save` rows of
`docs/formats/moment-report-file.md` would have to stop describing a published report that names neither.

## A5 (T4, 2026-12-25): Alt-tabbing away while a report is gathered still gets you the report
**Question:** What becomes of a report being collected when the window loses the keyboard focus?
**Options:**
- *Nothing: the request goes on collecting.* The picture is written by the capture's own thread and the copy
  of the world taken by the simulation's, and neither needs the window to be in front. The keys the system
  lets go of on focus loss arrive as releases, and only a press starts a report, so nothing is begun either.
- *Give the request up.* Would throw away a moment a player went to look something up about, which is the
  common reason to alt-tab in the middle of reporting one, and would need a rule for what counts as away.
**Chosen:** the first. A report keeps collecting across focus loss, and a player who comes back finds it
where he left it. Proved by
`WhatTheReportTook_WhenTheWindowLosesFocusWhileCollecting_KeepsTheRequestAndStartsNoOther`.
**To change it later:** `MomentReporting.WhatTheReportTook` would have to read `InputState.WindowFocused` and
cancel, and the goal would have to say what a player gets back when he returns.

## A6 (T4, 2026-12-25): A second press while a report is open tells you one is already being collected
**Question:** Does a press while a report is still open start a second report, queue one, or get refused?
**Options:**
- *Refused with the reason, and nothing queued.* There is one note being typed, so a second request from the
  key would report the same moment with nowhere to put its note; no folder is made for the refused press and
  the request already open is untouched.
- *Queued behind the open one.* A player holding the key would fill a disk with reports of one moment, and
  the note he is typing would belong to whichever request happened to be first.
**Chosen:** the first. The run's own bound on outstanding reports still stands behind it, for a game that
asks for one from somewhere other than the key. Proved by
`WhatTheReportTook_WithARequestAlreadyCollecting_IsRefusedWithAReasonAndQueuesNothing`.
**To change it later:** `MomentReporting` would have to hold more than one request and decide which one a
submitted note belongs to, and the note box would have to say which moment it is for.

## A7 (T6, 2026-12-25): One listing shows reports you asked for and reports a crash left, side by side
**Question:** Does the listing of reports keep one shape for both kinds, or give each kind a shape of its own?
**Options:**
- *One shape, each kind filling its own fields.* Every report is listed with its id, kind, time, game and
  content fingerprint, and then either what a crashed run came to or the note and the two ticks of a moment,
  with the other kind's fields empty. Nothing that already reads a listing of crashes has to change, and a
  tool reads one list whatever is in the folder.
- *A shape per kind, each kind's fields nested under its own name.* Tidier to read by eye, but it would move
  the fields a crash listing already has, so every reader of one would have to be changed, and a tool asking
  "what reports are there" would have to know both shapes before it could read either.
**Chosen:** the first. The kind is said in the one word the folder's name and the manifest both use, so a
reader can tell the two apart without opening anything. Proved by
`ReportList_WithAMomentBesideACrash_SaysWhichKindEachIsWithTheNoteAndTheTicks`.
**To change it later:** the two process test suites and the command's own tests read the fields where they
are now; moving them would mean changing each, and any tool outside the repo that reads a listing.

## A8 (T6, 2026-12-25): A run hands its control token to its moment reports as it does to its crash reports
**Question:** How does a token the run holds stay out of a moment bundle, when the run comes by it long after
the first press could have happened?
**Options:**
- *The run hands the secret to its moment requests, which hold one filter for the whole run.* The same shape
  the crash guard already has, so a game hands the same token to both; every report written after the
  handover knows it, including the copy of the run's own log, which is the way a token could reach a bundle
  at all.
- *Leave it.* Nothing in the engine writes the token into a log today, so a bundle holds none by luck rather
  than by design, and the format document already promises otherwise.
**Chosen:** the first. Proved by `Submit_ForARunHoldingAControlToken_WritesNoFileOfTheBundleHoldingIt`, with
a second test showing the same bundle does hold the token when nothing was handed over.
**To change it later:** the filter would go back to being made once a report rather than once a run, and the
promise in the format document would have to come out.
