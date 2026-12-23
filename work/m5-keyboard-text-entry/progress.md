# Progress

## Orchestrator note (2026-12-23): what this builds on, and lanes beside it
**What this builds on.** `main` holds `m5-widgets` (515a06bf): the widget registry (`WidgetTypes.Register`, `WidgetType`,
`StateOf<T>`, `WidgetLooks`), pointer routing, and the interface's input step in `GameHost.Input.cs`. Read
`work/m5-widgets/summary.md` first. Everything this goal depends on is on `main`.

**Performance.** The PC has been quiet since 22:00 on 2026-12-22, so a timing run while you develop is fine, one at a
time, noting how busy the PC was. Recording a baseline in the presentation suite waits for `m4-frame-bench` to reach
`main`: keep it as the last task, blocked with that reason, never counted as passed.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Online checks.** GitHub runs the full check on the finished goal's pull request, not on a branch push. The local
checks carry the work until then.

**A new project** in `Economicon.slnx` also goes in the solution filters under `.github/`; `GateSolutionTests` says
which.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Who owns what, so the lanes do not collide:**
- `m5-themes-text` is running: it owns style and text defs, how styles reach `WidgetLooks`, and `TextLayout`. Keep a
  text field's looks to one small record of its own, and change `TextLayout` only by adding to it.
- `m5-data-binding` is running: it owns view models, bindings and `GameHost.Frames.cs`. Put host input code in
  `GameHost.Input.cs`.
- `m5-charts` owns the chart and line files; `m4-frame-bench` owns the presentation bench and its suite.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## Planned 10 tasks (2026-12-23)

Ten tasks, two past the six-to-eight the planning skill asks for, which goal.md foresaw (*Risks and
unknowns*, "Goal size"): the goal carries two halves that barely touch (text in `Economicon.Platform`, focus
and fields in `Economicon.UI`) and eight *Done when* items, one of which is the gate. The split follows
goal.md's own *Approach* almost exactly; where it differs:

- The platform half stayed one task (T1) rather than splitting the clipboard off, because all of it is the
  same file set and the clipboard object is what the field's copy and paste in T5 is written against.
- goal.md's task 5 ("text editing model ... then the text field on the tree") became T5 and T6: the model is
  testable with no tree and the field on the tree pulls in the mouse, the draw list and the host's keyboard
  claiming, which is more than one session.
- goal.md's task 7 bundled the number field, the rebinding mod, the typing scene, the allocation tests and
  the gates. The rebinding mod moved into T3, beside the default pack it patches, because together they are
  *Done when* 3; the number field is T8 on its own; the scene, the allocation tests and the mod's focusable
  widget are T9. `finish-goal` runs the full gate and CI once at the end, so no task re-runs them.
- The held measurements are T10 alone, blocked from the start with goal.md's reason, never counted as passed.

**What each task proves.** T1 → *Done when* 4. T2 → 1. T3 → 3. T4 → 2. T5 and T6 → 5 (T6 also 7). T7 → 4, 5
and 7. T8 → 6. T9 → 7 and *Moddability*. T10 → the full-size half of 7, held. *Done when* 8 is the gate and
CI, which `finish-goal` confirms.

**Risks planned early.** Each risk sits inside the first task that needs its answer, as the skill asks, and
none is big enough to stop the goal, so none is a spike of its own:

- *Clusters* (what `TextLayout` reports per glyph) is T5's first acceptance criterion. It is the one risk that
  could reshape a model: `LaidOutGlyph` is `(Glyph, X, Y)` with no character index, and `LaidOutText` says a
  space gets no glyph, so turning a caret index into an x needs a decision before the model is written.
- *Focus after a rebuild* is T2's first criterion; `WidgetHandle` already exists for exactly this, so the
  decision is which of handle or index the focus field holds.
- *Injected text needs memory that outlives the push* is T1's first criterion, together with the ordered
  buffer's size and overflow rule.
- *Composition differs by system* is proved by injection in T7; a check with a real input method stays a
  follow-up in the summary, as goal.md directs.
- *Tests and the owner's clipboard* is T1's fourth criterion: the in-memory clipboard is the only one tests see.

**A constraint the plan is built around.** `Economicon.UI` references `Economicon.Core`, `Economicon.Content`
and `Economicon.Render`, and deliberately not `Economicon.Platform` (m5-widgets, A4), so the widget tree can
see neither `InputState` nor `Key` nor a resolved action. Navigation therefore has to reach the tree as a
value the interface owns, beside `PointerFrame`; that is T4's first decision record, and it is why T3 (the
bindings and the pack) comes before T4 rather than after it.

**Files outside src this plan expects an agent to change, each with its reason in progress.md when it happens:**
the `PublicAPI.Unshipped.txt` files of `Economicon.Platform` (T1), `Economicon.UI` (T2, T5, T6, T8) and
`Economicon.Host` (T6), a new default-bindings data pack and a new test pack under `testmods/packs` (T3), and
`TestMod.Presentation` with its own public API file (T9). No process file is needed by any task.

### Decision: what the frame's ordered keyboard event buffer is, and who frees an injected text buffer (T1, 2026-12-23)

**The question.** goal.md (*Approach*, "Order of events") says edits replay the frame's ordered buffer rather than
the key sets, and that an overflow keeps the oldest events. Before the shape is written down: what one event is,
how many the buffer holds, what happens when it overflows, and who owns the memory of an injected text event
(*Risks*, "Injected text needs memory that outlives the push").

**What the sources say.**

- `SDL_TextInputEvent` is `{ type, reserved, timestamp, windowID, const char *text }` and `SDL_TextEditingEvent`
  adds `Sint32 start, Sint32 length`, documented as "the position, in UTF-8 characters, where new typing will be
  inserted" and "the number of UTF-8 characters that will be replaced by new typing", both -1 when the system did
  not say (https://wiki.libsdl.org/SDL3/SDL_TextInputEvent, https://wiki.libsdl.org/SDL3/SDL_TextEditingEvent). So
  the text is a pointer, not the fixed array SDL2 had, and an event is not self-contained.
- `SDL_PushEvent` says only "The event is copied into the queue, and the caller may dispose of the memory pointed
  to after SDL_PushEvent() returns", which is about the `SDL_Event` itself and says nothing about the string
  (https://wiki.libsdl.org/SDL3/SDL_PushEvent). Neither event page says who owns the string.
- The source settles it. `SDL_SendKeyboardText` and `SDL_SendEditingText` set `event.text.text =
  SDL_CreateTemporaryString(text)`, and `SDL_CreateTemporaryString` is `return (const char *)SDL_FreeLater(
  SDL_strdup(string));`, which registers the copy in the pushing thread's temporary-memory list. On the way into
  the queue, `SDL_EVENT_TEXT_INPUT` and `SDL_EVENT_TEXT_EDITING` call `SDL_LinkTemporaryMemoryToEvent(event,
  event->event.text.text)`, which *looks the pointer up in that list* and moves the entry onto the event; a
  pointer that is not in the list is not linked and so is never freed by SDL. `SDL_PumpEventsInternal` then frees
  the linked memory of old events ("Free any temporary memory from old events"). Sources read this session:
  https://raw.githubusercontent.com/libsdl-org/SDL/main/src/events/SDL_keyboard.c (read in full) and
  https://raw.githubusercontent.com/libsdl-org/SDL/main/src/events/SDL_events.c.
- Two consequences. SDL's *own* text pointer is freed under us at the next pump, so the pump must copy the text
  out while it reads the event, never keep the pointer. An *injected* pointer is ours: SDL frees nothing and
  requires nothing, but the buffer must still be alive when the pump reads the event, which is after
  `SDL_PushEvent` returns.
- `SDL_StartTextInput(SDL_Window *)` turns the two events on for a window and "Text input events are not received
  by default"; `SDL_TextInputActive(SDL_Window *)` reports whether they are on
  (https://wiki.libsdl.org/SDL3/SDL_StartTextInput, https://wiki.libsdl.org/SDL3/SDL_TextInputActive). It gates
  SDL's own generation only, so an injected text event arrives whether or not it is on and the pump has to apply
  the same gate itself.
- The binding exposes `SDL_StartTextInput`, `SDL_StopTextInput`, `SDL_TextInputActive`, `SDL_SetClipboardText`,
  `Unsafe_SDL_GetClipboardText`, `SDL_HasClipboardText`, `SDL_malloc` and `SDL_free`, and no temporary-memory
  call: `SDL_CreateTemporaryString` and `SDL_FreeLater` are not in ppy.SDL3-CS 2026.1002.1 (read the symbol
  strings out of `SDL3-CS.dll`). Pushing text through SDL's own copying path is therefore not available to us.

**What one event is.** A kind, and the little each kind carries: typed text and an input method's composition
carry text, a key press and the system's repeat of a held key carry a `Key`, and a composition also carries the
caret and the count of characters new typing replaces, as the system gave them. Four kinds, because the buffer
has to be enough to replay an edit: goal.md's own read-back example is "a frame carrying `a`, Left, `b` reads
back in that order", and a field that did not see the Left between the two characters would write `ab` where the
player typed `ba`. Key *releases* stay out: nothing replays them, and the released key set already has them.

**Options for the buffer's memory.**
- *A struct per event in a fixed array, with the text in one shared `char` pool per frame* (chosen). The state is
  one object the pump rewrites, as `InputState` already is, so a frame allocates nothing; an event is a value
  with two offsets into the pool. A reader gets a `readonly ref struct` whose `Text` is a span of the pool, which
  is honest about the lifetime: it is good until the next frame begins, as the rest of `InputState` is.
- *A `string` per text event.* One allocation per typed character on the frame path, which the performance rule
  forbids outright, and a string would outlive the frame and invite a reader to keep it.

**How many it holds.** 64 events and 2,048 chars of text per frame. At 144 fps a frame is 6.9 ms: a person types
under 20 characters a second, the system repeats a held key at tens a second, and only a handful of keys can be
down, so a frame of real play carries single figures. The headroom is for an input method committing a sentence
at once and for a frame that ran long. 2,048 chars is eight times the 256-character field limit this goal builds,
so one commit can never be cut short by the pool. Together the two are about 3 KB, allocated once with the pump.

**What happens when it overflows.** Either limit: keep the oldest events, drop the rest, count them in
`EventsDropped`, and log one warning for the frame rather than one per dropped event. goal.md fixes the keeping
rule; the count and the line are what make a drop visible to an agent rather than silent, and the JSON reports
events received and events dropped (goal.md, *Performance*) while never carrying the text itself.

**Who frees an injected text buffer.** Nobody frees it: the injection's text lives in an arena of the `App`'s
own, a pinned managed block of 32 slots of 512 bytes, and a slot is claimed when text is injected and comes back
when the pump has copied the text out of the event - including when the pump then drops the text because text
input is not started, so a dropped event leaks no slot. The arena is pinned managed memory, so nothing has to be
freed by hand and no `Dispose` is added to `InjectedInput`, and it is created on the first injection, so an App
that never injects pins nothing. Claiming a slot when all 32 are out throws a `PlatformException` that says so,
which is a real bound rather than a silent overwrite: 32 injected text events can be waiting for the pump at
once, and a host pumps every frame.

**Options for that.**
- *A slot that comes back when the pump copies the text* (chosen). Exact: no buffer is reused while an event
  that points at it is still in the queue. It costs the `App` one field and the pump one call.
- *A ring with no return.* About 25 lines less, but the bound becomes a convention: the 65th text event injected
  before a pump silently overwrites the first, and nothing can detect it.
- *One allocation per injection, freed when the injector is disposed.* Also exact and simpler still, but it is a
  leak by design: a tool injecting a million characters holds every one of them.

## T1 (2026-12-23): the platform reports text, composition, key order and the clipboard

**What changed.** `InputState` now carries the frame's keyboard in the order it happened beside its key sets:
`EventCount`, `EventAt(int)` and `EventsDropped`, reading back `InputEvent` values of four kinds (typed text,
an input method's composition, a key press, the system's repeat of a held key). The text of a frame's events
lives in one `char` pool the pump rewrites, so nothing allocates per frame and no SDL type is in a public
signature. `Window` starts, stops and reports text input; `InjectedInput` gained `TypeText` and `ComposeText`,
whose text lives in `InjectedText`, an arena of the `App`'s own. `Clipboard` arrived with the two the goal
needs: `SystemClipboard`, the PC's own, and `InMemoryClipboard`, which is the only one any test makes.
`InputStateJson` reports how many things the keyboard did and how many were dropped, never the text.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 132.1s` (build ok, fast tests ok, guard scan
ok; the 3 s per-test limit was not judged because other programs used 40% of the PC). 24 tests in
`TextInputTests` and `TextInputOverflowTests`, 4 in `ClipboardTests`, 2 added to `InputStateJsonTests`. The
ones that carry the task:
`EventAt_ForTextAKeyAndMoreText_ReadsBackInTheOrderTheyHappened` (goal.md's own `a`, Left, `b` example),
`EventAt_AfterTheTextItWasReadFromIsWrittenOver_StillReadsWhatWasTyped` (the pump copies the text out rather
than keeping the pointer: the injection's slot comes back when the pump reads it, so the next injection writes
over those very bytes and a frame still holding the pointer would read the later text),
`TypeText_WhileTextInputIsStopped_ReachesNoInputState`,
`ComposeText_InTheFirstFrameAfterIt_ReadsBackWithItsCaretAndWhatItReplaces`,
`RepeatKey_InTheFirstFrameAfterIt_ReadsBackAsARepeatAndNotAPress`,
`TypeText_WithACharacterOutsideTheBasicPlane_ReadsBackWhole`,
`EventAt_InAFrameOfMoreKeysThanTheBufferHolds_KeepsTheOldestAndCountsTheRest`,
`EventAt_InAFrameOfMoreTextThanThePoolHolds_KeepsTheOldestAndCountsTheRest`,
`NextFrame_WhenTheBufferOverflowed_SaysSoOnceForTheFrame`,
`TypeText_PastTheSlotsWaitingForThePump_Throws`,
`HasPress_InAFrameThatCarriedOnlyText_IsTrue`, `HasPress_InAFrameThatCarriedOnlyARepeat_IsTrue`,
`NextFrame_WithTypingAndKeysEveryFrame_AllocatesNothing` (0 bytes over 64 frames of typing, composing,
pressing and repeating, after 8 warm-up frames) and
`Write_AfterAFrameOfTyping_HoldsNoneOfTheTextItself`.

**What I looked at, not only the tests.** The frame's JSON for a frame of typing, written through
`InputStateJson` exactly as a frame report or the control API writes it:
`{"frame":5,"window":{...},"keys":{"held":[],"pressed":[],"released":[]},"events":{"received":1,"dropped":0},
"mouse":{...},"gamepads":[...]}`. The typed text ("a dispatch nobody else should read") is nowhere in it, which
is what the goal asks of the output an agent reads.

**Decisions.** The decision record above (the ordered buffer and who frees an injected text buffer) was
written before the shape was fixed, and the two choices goal.md directs are logged as A1 and A2 in
questions.md. Smaller ones, each routine:
- `received` in the JSON is everything that arrived, so that `received` and `dropped` read as a pair; what the
  frame kept is `received` less `dropped`, and `EventCount` reports it directly. Chose this over `received` =
  what was kept, which would have made the two numbers add up to nothing an agent is looking for.
- The overflow line is one per overflowing frame, not one per dropped event: a frame that overflows carries
  tens of drops, and a frame loop that kept overflowing would bury the log the line exists to show up in.
- `Clipboard` is an abstract class with the two implementations the goal names, rather than a sealed class
  with a mode: the code-quality rule allows a base with two real implementations, and the two share no state.
- `SystemClipboard` takes an `App` and checks the owning thread on every call, which SDL requires of both
  clipboard calls. That is also what keeps a test from making one by accident: a test with no App cannot.

**Notes for review.** `src/Economicon.Platform/PublicAPI.Unshipped.txt` changed: it declares the members this
task adds (the frame's events, the two injections, the window's text input and the three clipboard types),
which the public API analyzer makes a build error until they are declared.

**Follow-ups noticed, none of them this goal's.**
- `SystemClipboard` has no test and cannot have one: a test of it would read or write the clipboard the owner
  shares with his own work, which goal.md (*Risks*) forbids. It is four SDL calls behind the same two methods
  the tested `InMemoryClipboard` implements. A check with the real clipboard by hand belongs beside the
  real-input-method check the summary already owes.
- SDL also sends `SDL_EVENT_TEXT_EDITING_CANDIDATES`, the list an input method offers. Nothing in this goal
  shows candidates, so the pump ignores it; a game that wants to draw the candidate list itself would read it.

### Decision: where the focus is kept, what a rebuild does to it, and what Tab does at a list or a table (T2, 2026-12-23)

**The question.** A screen is cleared and built again every frame a game wants it to be, and the indexes are
handed out again from the start. Something has to remember which widget the keyboard belongs to across that,
and it must never come back as whichever widget took the index. Tab also has to have an answer at a list and
a table, whose rows are not widgets of the tree at all.

**Options for keeping it.**
- *A `WidgetHandle` field beside the hovered and pressed ones* (chosen). `m5-widgets` settled the identity: a
  handle is the index together with the number the tree gave that widget, counted up once per widget and
  never handed out twice, and `WidgetOf` answers `NoWidget` for a handle whose widget is gone
  (`src/Economicon.UI/WidgetHandle.cs:8`, `WidgetTree.cs:208`). The focus is the fourth thing a screen
  remembers between frames after the hover, the press and the pointer's hold, and it is remembered the same
  way, so "a widget removed while focused loses the focus" needs no code of its own.
- *An index with a generation of the focus's own.* The same idea built twice, and two identities to keep in
  step.
- *A stable widget ID.* Those arrive with `m5-ui-control`; nothing in the tree has one yet, and inventing one
  here would be the other goal's design made by this one.

**What is answered as focused.** `Focused` is the handle's widget only while the keyboard can really reach
it: its kind still takes the focus, and the screen still shows it. So a button disabled under the player's
hands, and a widget in a tab he has just chosen away, both stop holding the keyboard without anything having
to tell the tree so, which is the same rule the pointer already follows for a disabled button
(`ButtonType.TakesPointer`). The handle itself is left alone, so a tab chosen back shows its widget focused
again.

**Options for the order.**
- *Tree order, the order the screen reads in: a widget, then what it holds* (chosen). It is what the layout
  and the draw already walk (`WidgetTree.Layout.cs`, `Descend`), so Tab visits the widgets in the order they
  are drawn, and a kind that shows one child at a time hides the rest from Tab exactly as it hides them from
  the layout, the draw and the hit test. The walk needs no stack and no array: the next widget is the first
  child shown, else the next widget beside it, else the next beside the nearest widget above it.
- *The order the widgets were added, which is the index order.* One forward scan, cheaper still, but wrong:
  a table inside the chosen tab is added after the list that follows the tabs, and Tab would reach the list
  first. The test
  `FocusTheNext_OverAScreenOfEveryKind_VisitsWhatTakesFocusInTreeOrderAndWrapsAtTheEnd` is written on a
  screen where the two orders differ, so it fails if the walk ever becomes an index scan.

**What takes the focus.** A kind answers for itself, through `WidgetType.TakesFocus`, which is false unless
the kind says otherwise - so a label and a container are not stops, a disabled button and checkbox are not
stops while they are disabled, and a kind a mod registers is a stop the moment it says it is. This is a
second question beside `TakesPointer` rather than the same one: a field that is read by the keyboard but not
by the mouse, and a bar a mod draws that answers the mouse but holds no keys, are both reachable this way,
and the two can differ per widget.

**Tab at a list and at a table.** Each is one stop, not one stop per row: the rows are the widget's own, and
a table of 10,000 rows would otherwise take 10,000 presses to walk past. goal.md already gives the rows to
the arrow keys (*Done when* 2), so Tab enters the list, the arrows move inside it, and Tab leaves it for the
next widget. The tabs widget is one stop too, for its strip of headers; what the chosen tab holds is the next
stop along, which is how the keyboard gets into a tab's content without a key of its own.

**Bringing the focus into view.** A widget a scroll container has taken out of sight is scrolled back by the
least it takes, innermost container first. Moving the inner container's content moves the widget inside the
outer one as well, so the box the next container up is measured against is carried down by however far the
last one really moved, clamped to the range the last layout found. Measuring every container against the
first box instead over-scrolls the outer ones, which the nested test
(`Focus_AWidgetInAScrollContainerInsideAnother_ScrollsBothByTheLeastEachTakes`) catches: dropping that one
line leaves the outer container at 40 where 20 brings the widget in.

**What the mark looks like.** A pale blue two units thick, round all four edges of the widget, drawn after
every widget and before whatever a kind draws over the whole frame, so a focused container is marked over
the children inside it and a note opening over the screen still covers it. It is under the focused widget's
own clip, so a focus a scroll container has taken out of sight shows nothing. Both the colour and the
thickness are `WidgetLooks` values like every other, so a game or a theme passes its own, and a screen that
marks the focus another way passes a thickness of nothing and gets no mark. Neutral colours are the
engine's own test look, as goal.md asks of the pictures.

**What a press does.** A press gives the keyboard to the widget it begins on, as every desktop does, and a
press on something the keyboard cannot be given to - a label, a disabled button, the screen behind them -
leaves the focus where it was rather than taking it away, so clicking a chart will not silence the field
being typed in. The pointer leaving the window does not touch the focus either: the keyboard belongs to the
screen, not to where the mouse is.

## T2 (2026-12-23): the widget tree has a focus, a Tab order and a visible mark

**What changed.** `WidgetTree` gained `Focused`, `IsFocused`, `TakesFocus`, `Focus`, `FocusTheNext` and
`FocusThePrevious` (`WidgetTree.Focus.cs`), and `WidgetType` gained `TakesFocus`, which the button, the
checkbox, the list, the table and the tabs answer. A press moves the focus (`WidgetTree.Pointer.cs`), and
focusing a widget scrolls it back into view. The focused widget is drawn with a mark round its four edges,
after every widget and before anything drawn over the whole frame, in `WidgetLooks.FocusMark` and
`FocusMarkThickness`. `UiFrameReport` and its JSON carry `focusedWidget`, so an agent reading a frame sees
where a typed key would land.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 121.3s` (build 22.0s, fast tests 90.8s,
guard scan 8.5s; the 3 s per-test limit was not judged because other programs used 39% of the PC). 26 new
tests. The ones that
carry the task: `FocusTheNext_OverAScreenOfEveryKind_VisitsWhatTakesFocusInTreeOrderAndWrapsAtTheEnd` and
`FocusThePrevious_FromNothingFocused_VisitsTheSameWidgetsBackwardsAndWrapsAtTheStart` (the order, both ways,
with the wrap), `FocusTheNext_WithTheLabelTheDeadButtonAndTheHiddenButtonOnTheScreen_VisitsNoneOfThem`,
`FocusTheNext_OnAnEmptyScreen_FocusesNothingWithoutError`,
`Focused_AfterTheFocusedWidgetWasRemovedByARebuild_IsNoWidgetRatherThanWhatTookItsIndex`,
`Focused_AWidgetDisabledWhileItHeldTheFocus_IsNoWidget`,
`Focused_AWidgetInATabChosenAwayWhileItHeldTheFocus_IsNoWidget`,
`ReportPointer_APressOnAWidgetThatTakesFocus_MovesTheFocusToIt`,
`Focus_AWidgetBelowTheViewOfItsScrollContainer_ScrollsItUpIntoView`,
`Focus_AWidgetAboveTheViewOfItsScrollContainer_ScrollsItBackTowardsTheTop`,
`Focus_AWidgetInAScrollContainerInsideAnother_ScrollsBothByTheLeastEachTakes`,
`WriteDrawList_TheFocusedWidget_PutsTheMarkRoundEachOfItsFourEdges`,
`WriteDrawList_TheFocusOfAWidgetAScrollContainerHidesEntirely_PutsNoMarkInTheList`,
`FocusTheNext_RoundAScreenOfAThousandWidgets_AllocatesNothing` (0 bytes over 2,000 moves on 1,000 widgets,
after 20 warm-up moves) and
`GameHostTests.NextFrame_AfterAClickOnAButton_ReportsThatButtonAsTheWidgetHoldingTheKeyboard`.

The nested scroll test was checked against a mutation of the line it covers: dropping the carried-down box
leaves the outer container scrolled to 40 instead of 20 and the test fails.

**What I looked at, not only the tests.** The two pictures in `work/m5-keyboard-text-entry/pictures/`,
written by `FocusPictureTests` and opened: `focus-on-the-button.png` shows the pale blue mark round the
numbered button with the label, the checkbox and the list unmarked, and `focus-on-the-list.png` shows the
same screen after two presses of Tab, with the mark round the list and the button plain again. The frame's
JSON out of a running host, through the same writer a frame report uses, reads
`{"widgetsLaidOut":0,"glyphRunsRebuilt":0,"uiDrawCalls":1,"hitTests":1,"focusedWidget":-1}` before the click
and `"focusedWidget":1` after it.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt` changed: it declares the six members of the
tree, the kind's `TakesFocus`, the two looks and the frame report's new field, which the public API analyzer
makes a build error until they are declared. `UiFrameReportTests.Of_ATreeAndTheInterfacePass_...` and
`Write_AFrameOfInterface_...` were renamed and extended because the report they check now carries a fifth
field; both keep every assertion they had. Four host tests
(`NextFrame_APressOnAButton_...`, `..._AClickOnATabHeader_...`, `..._AClickOnATableHeader_...`,
`..._AClickOnATableRow_...`) read their pixel a mark's thickness further inside the widget: a click now
gives the widget the keyboard, and the mark that follows lies along the very edge they used to sample. Every
assertion is the one it was, at a point the mark does not cover. `WidgetPictureTests` reads its button's
face the same way, and `work/m5-widgets/pictures/widgets-pressed.png` is written again: the picture that
goal left shows a pressed button, and a pressed button now also holds the keyboard, so the mark belongs in
it. The other two of that goal's pictures are unchanged.

**The gate was red when the session opened, and not from this branch.** Two tests of
`SampleScene.Run.Tests` failed because an earlier interrupted run had left the sample packs beside the test
binaries renamed to `samples-aside`: the fixture moves that folder away for the length of one test and moves
it back, and a run killed between the two leaves it moved. Renaming it back made all 44 pass. Follow-up: the
fixture could put the folder back on set-up when it finds it moved, so an interrupted run does not leave the
whole repository red for every session after it.

**Follow-ups noticed, none of them this goal's.**
- Nothing clears the focus by hand yet: `Cancel` leaving a field and a window losing the keyboard are T4's
  and T6's, and each will want a way to say the screen holds nothing. The rule above means a screen that
  simply stops showing the widget needs none.
- A kind that shows one child at a time hides the rest from Tab through `ShownChild`, which the layout
  fills in. A screen that has never been laid out reports every child shown, so the order is only right
  after a layout. Every frame lays out before it reads keys, so nothing in the goal reaches it.
