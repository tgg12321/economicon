# Keyboard control and typing

## For the owner
**What changed for you:**
- Tab and the arrow keys move through every screen, with no mouse
- Boxes for words and numbers, with copy, cut and paste
- Game shortcuts stay quiet while you type, and keys can be rebound

**Before you merge:**
- Try typing Japanese in a box by hand: no real input method has been tried yet
- Check copy and paste against your own clipboard once; tests never touch the real one

## Details

**T10 is done (2026-12-25): measured on the quiet PC, inside every budget; the numbers are the last entry of progress.md. What this
summary says below about T10 being open is from before that.**

### What was built

Nine tasks, T1 to T9, plus the two the first review turned up (T11, T12). T10, the full-size measurement on
the quiet PC, stays **open** as goal.md allows (see *Held measurements* below).

- **T1, the platform reports text.** `InputState` now carries the frame's typed text, composition updates and
  key repeats as one ordered, fixed-size buffer (64 events, 2,048 chars of text, about 3 KB allocated once
  with the pump), read back in arrival order, with no SDL type in a public signature. `InjectedInput` injects
  each kind; the pump copies the text out of the event rather than keeping SDL's pointer, and an injection's
  text lives in an arena of the app's own. Clipboard text goes through an object the host owns, with an
  in-memory version every test uses, so no test touches the real clipboard. Overflow keeps the oldest events,
  counts the rest and logs one line for the frame; the frame JSON reports events received and dropped and
  never the text.
- **T2, the tree has a focus.** Tab and Shift+Tab visit every enabled widget once in tree order and wrap;
  disabled and hidden widgets are skipped; an empty screen takes both. The focus is a `WidgetHandle` beside
  the hovered and pressed ones, so a widget removed while focused loses the focus instead of handing it to
  whatever took its index. A click gives the keyboard to the widget it begins on, a focused widget a scroll
  container took out of sight is scrolled back, the focus is drawn as a pale two-unit ring, and the frame's
  interface JSON names the focused widget.
- **T3, modifiers and a navigation data pack.** `InputBindingDef` takes an optional modifier list (left and
  right count the same, the longest match wins the key, a binding without the field fires as before). Every
  binding file already in the repo loads unchanged. The default navigation keys ship as an ordinary pack,
  `packs/economicon.ui`, with no engine source file naming a navigation key, and a mod in
  `testmods/packs/testpack-ui-rebinding-mod` rebinds one, adds one and removes one by patch.
- **T4, keys inside the widgets.** Arrows, Home, End and the Page keys move through a list, a strip of tabs
  and a table of 10,000 rows, and the row reached is laid out on screen. Holding a key repeats the move from
  the platform's own repeats, not a timer of the interface's. Activate presses a button, toggles a checkbox
  and sorts by a focused header. A 10,000-row table re-lays out only the rows its box shows, and the frame
  allocates nothing.
- **T5, the editing model.** `EditableText` holds at most 256 UTF-16 units in a buffer allocated once; the
  caret moves by character, by word and to each end, keys extend a selection, select all works, and copy, cut
  and paste go through T1's clipboard. A paste over the limit keeps what fits; line breaks never make a second
  line. A caret step never lands inside a character above the basic plane or between a base character and its
  combining mark. Text wider than the field scrolls so the caret stays in view.
- **T6, the field on the tree.** A text field is registered through the same widget registry the engine's
  other kinds use, takes focus, draws its text, caret and selection, and reports its text and a changed flag
  for the data-binding hand-off. A press places the caret, a drag extends the selection, a double-click
  selects a word, Cancel leaves the field, and focus lost mid-drag ends the drag. While a field has focus no
  keyboard action is submitted to the game; while another widget has focus only the navigation keys are held
  back; with nothing focused the game gets every key; and a key held since before the field took focus stays
  with the game until it is released.
- **T7, a running host.** On the software device, a typed character and a focus move are both in the pixels of
  the first frame begun after the event. The host starts text input on its window while a field holds focus
  and stops it when the focus leaves; an offscreen host neither starts it nor fails. An injected composition
  shows inside the field and commits as text; focus lost mid-composition leaves no half-composed text. A
  paste reaches the field, a key bound to a command gives no order while a field has focus and does give one
  after, and a warmed frame of typing and focus moves allocates nothing.
- **T8, the number field.** It reads and writes `long` and `Fixed64` in one plain form whatever the system
  language (tested under at least two cultures), enforces a range, and refuses letters and overflow without
  losing what was typed; the refusal is readable from its state and shown on the field's own face.
- **T9, the typing scene and a mod's field.** `typing-load` types a character and moves the focus on every
  frame over the same 2,000-widget screen the pointer scene uses, allocating nothing per warmed frame, and
  its JSON reports the focused widget, events received, events dropped and glyph runs rebuilt and never any
  text. `TestMod.Presentation` registers `testmod:order-slip`, a kind that takes focus, reads text and
  composition and moves its caret by the same public members the engine's own field answers, driven by keys
  alone in its tests.
- **T11 and T12, from the first review.** `EditableText.Show` now forgets the composition it replaces (a view
  showing a value mid-composition used to throw or delete the wrong run; the number field shows through the
  same call). The caret coming back into view in a field wider than its box is now covered through the tree
  and by its bound key in a running host.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full            # the full gate: GREEN in 1,572.4s at this head
dotnet test tests/Economicon.UI.Tests                    # the tree, the focus, both fields, the model
dotnet test tests/Economicon.Platform.Tests --filter "FullyQualifiedName~Text"   # text, composition, repeats
dotnet test tests/Economicon.Host.Tests --filter "FullyQualifiedName~Typing"     # typing in a running host
dotnet run --project src/Economicon.Cli -- content ids packs/economicon.ui testmods/packs/testpack-ui-rebinding-mod --json
```

Pictures under `work/m5-keyboard-text-entry/pictures/`: `focus-on-the-button.png`, `focus-on-the-list.png`,
`text-field-with-a-selection.png`, `refused-number.png`. There is still no CLI verb that runs either drawn
scene; registering the typing scene in `econ bench` is T10.

### The final review

**Adversary round 2 (2026-12-23): SHIP, no findings.** Round 1 (at `cbb6e209`) returned FIX FIRST with two
blocking findings, which became T11 and T12 and are fixed and committed. Round 2 confirmed both: with only the
`ForgetTheComposition();` line removed, all four new composition tests go red with the same throw round 1 saw;
with the caret term dropped from `TextFieldWidget.Stale`, both new caret tests go red. Round 2 also checked
the diff since round 1: additions only, no test removed, skipped or loosened, no suppression, no budget or
baseline changed, no process file touched.

**Disagreements: none.** No finding of either round was disputed.

The adversary's own fast check went red in its worktree while this session's full gate ran beside it
(`SampleSceneRecolour` timed out twice out of the simulation driver); both pass alone and neither file belongs
to this goal - they came in with the data-binding merge. It is recorded in progress.md and is not a finding.

### Assumptions (questions.md), any of which you can reverse

Nine are marked `Owner review:` because they carry a trade-off that would cost something to change later.

- **A1 (owner review):** edits replay the frame's ordered list of keys and text, not its key sets.
- **A2 (owner review):** injected text lives in an arena the app owns, not in SDL; nothing has to be freed.
- **A3 (owner review):** a binding lists its modifiers by name, and the longest match wins the key.
- **A4 (owner review):** the modifiers are named shift, control, alt, gui and shortcut.
- **A5 (owner review):** the navigation keys are the ones every desktop already uses.
- **A6 (owner review):** the twelve navigation moves are the engine's own; only their keys are data.
- **A7:** pasting two lines into a field keeps both lots of text, joined into one.
- **A8:** a word step treats letters, punctuation and spaces as three different things.
- **A9 (owner review):** the interface says which keys it took, and a held key stays with the game.
- **A10 (owner review):** a widget kind that follows a press is offered every frame of it.
- **A11 (owner review):** typing works in a host with no window, so an agent can type headlessly.
- **A12 (owner review):** editing a field is a second closed set of actions beside the moves.
- **A13 (owner review):** a composition is held in the field's own text and taken out if abandoned.
- **A14:** the editing keys are the ones Windows' fields use, with whole words on Control.
- **A15:** a number field reads and writes numbers exactly as the game's own files do.
- **A16:** a refused number is marked by the field's own face.
- **A17 (owner review):** a mod can see when the text it is drawing has moved.

### Decisions recorded with their evidence (progress.md)

- **T1:** one event is a key, a text commit or a composition update; 64 events and 2,048 chars a frame, about
  3 KB allocated once; an overflow keeps the oldest, counts the rest and logs one line; an injected text
  buffer is a slot of a pinned arena that comes back when the pump has copied it, over a ring with no return
  or one allocation per injection.
- **T2:** the focus is a `WidgetHandle` beside the hover and the press, reusing the identity m5-widgets
  settled, over an index with a generation of its own; Tab walks tree order; a list and a table are one stop
  each, not one per row.
- **T3:** the modifier field is a list of names resolved once at load, so a frame still resolves in one pass;
  `gui` follows the engine's own key names, with `shortcut` as the cross-platform one; the navigation
  defaults bind Tab and Shift+Tab between widgets, the arrows inside one, Home, End and the Page keys.
- **T4:** a navigation action reaches `Economicon.UI` as a resolved action from the host, since the interface
  holds no reference to the platform; arrows stop at a list's ends rather than wrap, as every desktop list
  does.
- **T5:** a caret position becomes an x through `TextLayout.PenAfter`, which adds kerning and advance per code
  point, since the layout carries no character index per glyph and writes no glyph for a space; a caret step
  follows whole text elements, so one step crosses a surrogate pair or a base-plus-combining-mark cluster.
- **T6:** a press becomes a caret position through `TextLayout.PenAfterEach` into a buffer allocated once with
  the field, rather than measuring every prefix again.
- **T7:** a composition lives in the field's own text while the method composes, which is the shape SDL's own
  demo uses and the one that reaches the player's eyes through the paths the field already has.
- **T8:** a number field reads and writes `NumberText`, exactly the form a modder writes in a file; a refused
  number is marked by the field's face, the one mark visible on an empty or focused field.
- **T9:** the typing scene shares one screen builder with the pointer scene; a measured frame both types and
  moves the focus, so the measured frame is the worst one.
- **T11:** `Show` forgets the composition rather than abandoning it first, since an abandon would cut into the
  value the view has just put in and would throw on an empty `Show`.

### Notes for review in the full gate output, with their reasons

None of them is a failure; the adversary read every line and found a reason in progress.md for each.

- `tests: test removed or renamed: Of_ATreeAndTheInterfacePass_ReadsTheFourNumbersOfTheFrame` and
  `Write_AFrameOfInterface_WritesEachOfTheFourNumbersBack` - both renamed and extended in T2 because the
  frame report now carries a fifth field (the focused widget); every assertion they had is kept.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt` changed - declares the text, composition, repeat,
  clipboard and `KeysTaken` members from T1 and T6; the public API analyzer makes an undeclared public member
  a build error.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed - declares the focus, field, model, number-field and
  look members from T2, T5, T6, T8 and T9, for the same reason.
- `src/Economicon.Host/PublicAPI.Unshipped.txt` changed - adds `GameHost.TextInputStarted`, which is how a
  test and an agent see that the host started text input on its window (T7).
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` changed - declares the order slip and its kind (T9).

### Held measurements, still open

- **T10, the full-size run on the quiet PC.** Held by goal.md (*Performance*): it waits on the pause on heavy
  performance work being lifted and on `m4-frame-bench` reaching `main`. When it runs:
  `dotnet run -c Release --project src/Economicon.Cli -- bench presentation`, at 2560x1440 over 2,000
  widgets, asserting the typed character and the focus move still land in the first frame begun after the
  event and 0 bytes a frame, and recording the scene's first baseline.
- **A real input method has never been tried.** CI proves composition by injection only, as goal.md
  (*Risks*) allows. A check by hand on the owner's PC is still owed.
- **The real clipboard has never been touched by a test**, by goal.md's own rule. `SystemClipboard` is four
  SDL calls behind the two methods the tested in-memory version implements; a check by hand belongs beside
  the input-method one.
- **The windowed half of "the host starts and stops text input"** is proved by the render smoke run's exit
  code, not by a test; the offscreen half is tested.

### Follow-ups (not this goal's work)

- `econ content validate packs/economicon.ui` reports 17 faults on a correct pack, because no engine module
  registers the binding def type; the fix changes every content fingerprint, so it is its own change.
- `ActionState.WasReleased` reads false when a modifier is let go while its key is still held; `IsHeld`, which
  is all this goal reads, is right.
- A table scrolled into view is measured against its own box, not the clip over it; nothing here nests a table
  that way.
- `TryAction` answers one action per key where two bindings name as many modifiers as each other.
- A caret at the very end of wide text sits on the field's right edge, so whoever draws it reserves its line.
- A second press beginning in the frame a first is released in reaches its widget a frame late.
- `WidgetLooks.Neutral` is at the file's length limit and would read better as one property per kind.
- An abandoned composition leaves the field reading as changed.
- The claim is worked out at the start of a frame, so focus gained part-way through it claims one frame late.
- A number field reads its text lazily, so two edits with no read between leave the earlier value answered.
- A mod's kind cannot clip its own text: `UiDrawList.ClipTo` is internal (pre-existing from m5-widgets), so
  T9's "the fix is one call in the mod's own kind" is not in fact a call a mod can make today.
- `WidgetTree.Navigate` answers "taken" for a move inside an empty list or table, so that key is held from the
  game although nothing moved.
- `TextFieldType.LayOut` returns 1 unconditionally, so `glyphRunsRebuilt` over-counts for this one kind on a
  frame where only the caret moved.
- The typing scene counts a character as taken whenever the tree answers, even when the 256-unit buffer
  refused it; once the field saturates, measured frames lay nothing out. Worth a reset before T10's run.
- The typing scene never composes or pastes; those paths are proven in the host's tests, not in a
  2,000-widget frame.
- A caret quad drawn left of the field's content box is clamped to the box edge rather than clipped away
  (round 2), which makes pixel-level caret assertions weaker evidence than they look. Not reachable while the
  caret term stands, since layout runs whenever the caret moved.
- Flaky on a busy PC, none of them this goal's: `DrawnTableLoadTests.RunTick_FrameAfterFrameOverSortsAndScrolls_AllocatesNothing`
  (24 bytes from another thread), `ServeCommandTests.Stop_WhileAnotherClientIsStillBeingAnswered_...`,
  `SampleSceneFailureTests.Run_WithNoPacksBesideIt_...` and, in round 2, `GameHostTests.SampleSceneRecolour_...`.
  A budget that only holds on a quiet PC is wrong, so these are worth a task of their own.

**Questions parked for you: none.**

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` at the code head `b8ac4d9c` (the commits after it are notes
and status only): **GREEN in 1,572.4s** - build 151.3s, tests (all) 1,405.0s, guard scan 15.7s, with the five
notes listed above and no failure.

Full-gate time, before and after this goal, both on this PC with nothing else of the owner's running: at the
merge base `d02e9376` **GREEN in 1,224.8s** (build 135.0s, tests (all) 1,080.8s, guard scan 9.0s); at this
head **GREEN in 1,572.4s**. The goal adds about 5 minutes 48 seconds, nearly all of it tests (+324s), for
the roughly 390 test cases this goal adds, among them the drawn-host and
allocation ones, which are the slow kind. Both runs were measured in Release with
the same script; the head's run shared the PC with nothing but this session.

`tradegame-game`, pointed at this worktree with `EngineRoot` and otherwise unchanged:
`scripts/check.ps1 -Full` **GREEN in 103.0s** (build 43.5s, tests (all) 54.5s, guard scan 4.9s), exit 0, with
`git status --porcelain` empty there before and after.

No online run exists for this branch yet and none can be started from a session: since the owner's change of
2026-12-22 the check workflow runs on a pull request, on `main`, nightly or by hand, and `gh workflow run` is
outside the set an agent may use. CI therefore runs when this pull request opens, and its result is the first
full Release run of these commits on the three systems. The Mac runs only at night (owner, 2026-12-23), so
its absence here is no gap.
