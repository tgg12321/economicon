# Readable panels

## For the owner
**What changed for you:**
- The four panels now have a margin and a solid background
- Text no longer touches the edge or mixes with the world behind
- A pack setting something a panel cannot use is refused by name

**Before you merge:**
- Open each panel in the game: the text sits in from the edge and the yard is hidden
- A pack that sets something a widget cannot use now fails to load, rather than being ignored

## Details

### What was built

A container's look gained a `backdrop`, a colour a theme's style may name. A row, a column or a scroll view
whose resolved style names one is painted across its whole box by the widget tree
(`WidgetTree.Drawing.WriteTheBackdrop`), before its children and inside the clip of any scroll container above
it; one whose style names none draws nothing, exactly as every container did before, so no existing picture
changed by itself. It is reached through packs alone - no code - and follows a theme switch, a presentation
reload and a mod's patch, with the pack and line it came from in the resolved theme's JSON.

Every widget kind now declares which fields of a widget definition it reads (`WidgetType.FieldsItReads`, a
`[Flags] WidgetFields`), and a layout that writes a field the kind reads none of is refused at load as
`field-the-widget-kind-has-not`, naming the pack, the file, the line, the screen, the widget, the field and
the fields that kind does read. A kind a mod registers says what it reads through the same member. This is a
refusal, not a warning: see assumption A2 below, which is the one the owner is most likely to want to reverse.

The idle game's pack then used both: its theme gained a `panel` class of `engine:column` (8 pixels of margin
on every side, a `#14141e` backdrop), and the four panel screens carry `"styleClass": "panel"`. The yard's own
column deliberately does not, so the workshops still show through it. Nothing was written in code; both reach
the screens through the pack's own files, which is the path a mod patches them by.

T4 measured the drawing descent 1.6 times slower than `main` on a container-heavy scene, because it now read
every container's style to ask about a backdrop. T5 fixed that: a resolved theme answers once whether any of
its styles names a backdrop (`ResolvedTheme.NamesABackdrop`), and the descent reads that answer once a frame,
so a theme naming none costs what it cost before this goal.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full

dotnet run --project src/Economicon.Cli -- content validate samples/IdleGame/pack samples/IdleGameScreens

dotnet run --project samples/IdleGame -- Run --control tmp/look --screen idle.screens:workshops --size 480x700
dotnet run --project src/Economicon.Cli -- call ui:tree --run tmp/look
dotnet run --project src/Economicon.Cli -- call world:screenshot --run tmp/look
dotnet run --project src/Economicon.Cli -- call host:stop --run tmp/look
```

The panel reports `"state": {"backdrop": true}` and its first child's bounds begin at `{"x": 8, "y": 8}`, so
both the backdrop and the margin can be checked without opening a window. Adding `"padding"` to a column in
any pack and running `content validate` gives the fault named above.

The pack author's page is `docs/formats/screen-styles.md`; three of its examples are loaded as a real pack by
`DocumentedPanelTests`, so a field renamed in the engine turns the page's tests red rather than leaving it
telling a modder to write something the load refuses.

### Adversary verdict

**SHIP, round 1, no blocking findings.** It attacked the T5 shortcut for staleness, the merge with `main` for
semantic conflicts, T2's refusal as a breaking change for shipped packs, the drawing order and clipping, the
moddability path and the *Done when* items, and mutated the code to check the tests hold: stubbing the
painting out turned 12 of 21 backdrop tests red, shortening the style field count turned 66 of 105 theme tests
red, every one of the 25 widget-definition fields matches what its kind actually reads, and
`econ content validate` is `no faults` over every committed pack of widgets in the merged tree. At 16 times
the authors' scale (1,024 panels, 500 frames) it allocated 0 bytes whether painting or not.

**Disagreements: none.** Its ten notes are all recorded, one fixed in this session and the rest as follow-ups
in progress.md and below.

### Assumptions the owner can reverse

- **A1 (T1): a panel's background is set in the look, not on the panel.** A pack asks for a backdrop through a
  style field the theme resolves, not a property on the widget. Chosen over a widget property because a
  container has no kind object (so a container-only property would need special-casing in exactly the
  reporting T2 adds), because a pack that only reskins a game could not otherwise turn a panel on or off, and
  because no shipped theme writes the field, so every existing picture stays as it was by construction.
- **A2 (T2): a setting a panel cannot use stops the pack loading.** A property written on a widget whose kind
  reads none of it is a refusal, not a warning the load goes on past. Chosen because every other field a kind
  cannot use is already a refusal of this same fault kind, and because `ContentError` carries no severity at
  all, so a warning would be a new idea for every loading stage decided here for one field.

### Decisions recorded in progress.md

- How a pack asks for a container's backdrop: a style field over a widget property (T1, the two options
  compared against the surfaces opened; A1 above).
- Whether an unusable field is a refusal or a warning: a refusal (T2; A2 above).
- An instance field over a static one for the field table: a presentation assembly holds no static field of
  its own, so one process can run many games (T2).
- A class of the column style over a style of its own kind: a class falls back field by field, so the panel
  style says only what differs and a column without the class is untouched (T3).
- 8 pixels of margin over 12: the market panel's children come to 596 pixels of its 620, so 12 would fit
  exactly with nothing to spare and the screens must keep fitting at every size (T3).
- `#14141e` for the backdrop, the colour the theme already names as a container's background, over a new one:
  the look is the owner's and this takes no new decision (T3).
- A page of its own over a section of the canonical def files page: that page is about how any def file is
  written, and nothing in `docs/` documented screens at all (T4).
- The pack id `sample` for the page's examples, matching the canonical def files page (T4).
- The once-a-frame answer on the resolved theme over a flag on the tree: the theme is what knows, it is
  computed where the styles are already in hand, and a tree that switches themes cannot hold a stale answer
  (T5).

### Notes for review from check.ps1

- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed (the declared public API). Reason: the new style field is
  a public addition on `StyleDef`, `PackStyle` and `ResolvedStyle`, with `StyleField.Backdrop` appended last so
  no existing field is renumbered, and `WidgetFields` with `WidgetType.FieldsItReads` is what lets a kind a mod
  registers say which fields it reads. Both are additions only, which goal.md's *Permissions* allows. This is
  the only note on the branch, across every run.

`TextFieldType.ReportARangeWrittenOnATextField` was deleted in T2 and is not a note, because no test was
removed or renamed: the general check reports a range on a text field now and
`Load_ATextFieldGivenANumberFieldsRange_ReportsThatItReadsNoNumber` is unchanged and green. The adversary
confirmed the coverage and noted only that the new sentence says less than the old one (follow-up below).

### Parked questions

None. Both `Q` entries were answered as assumptions A1 and A2 above.

### Follow-ups (none is a task: the goal's own use reaches none of them)

- Nothing guards the widget definition's fields against the `WidgetFields` enum: a field added tomorrow and
  forgotten in the enum would go unreported again, the very thing this goal removed. A reflection check would
  give it the protection the theme's field count already has.
- Two tests are load-flaky on this PC and belong to the quality tests, not this goal: the music track's
  allocation budget and the left-running-programs one. The run also timed out several base-build tests whose
  nested build has a flat six-minute limit.
- `Run_OfAPanelScreen_PaintsOutTheYardBehindThePanel` asserts what the style names rather than that a quad was
  written, so its name claims more than it checks; the painting itself is held by `ContainerBackdropTests`.
- The general fault names the fields a kind does read but not the kind a value belongs on, which the deleted
  text-field check did.
- `engine:tooltip` declares no `says`, so a tooltip's note cannot be a worded text and a pack writing `says`
  on one is refused rather than ignored. Pre-existing; no pack in the repo writes it.
- A style naming `backdrop` on a kind that is drawn (a button, a table) is still ignored without a word: the
  check reports fields a widget's *kind* reads none of, not style fields a kind reads none of.
- A new style field costs five edits in lockstep and only the field count fails when one is missed; borders
  and rounded corners, the named out-of-scope next steps, will each pay that.
- A game whose theme names a backdrop on the plain column style pays the per-container style read across its
  whole tree, which is the 1.6 times T4 measured. The idle game has one panel per screen, so nothing in the
  repo feels it.
- The benchmark against `main` was taken on a busy PC; the command to repeat it in a quiet window is in T4's
  progress entry. The adversary accepted those numbers plus the structure of the fix, which it did verify.
- Three button labels are wider than the buttons holding them, visible before this goal too; about the
  wording and the button width, not the panel.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 922.9s** (build 30.7s, all tests 881.2s, guard
scan 10.9s), one note for review, the `PublicAPI.Unshipped.txt` one above. Run locally because this goal
changed what the graphics card draws. The branch was merged with `origin/main` (102 commits, `d146bdb2`)
before the review, with no conflicts.

Two earlier runs of the same command on the same tree went red while other agents were using the PC, each on a
different set of tests, none of them this goal's and all of them green on the quiet run: the first on the
music track's allocation budget and one devtools plots tick, the second on the nested six-minute build limit
of the base-build and release-build tests and two devtools frame waits. Each failing test also passed on its
own, and both whole projects passed under moderate load (173 and 130 tests). No CI run exists on the branch
yet; the pull request starts its own.
