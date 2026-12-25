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

### Decision: What shape does the modifier field take, and who wins a key two bindings match on? (T3, 2026-12-23)
**Options:** (a) *An optional list of names* (chosen): `"modifiers": ["shift"]`, left out entirely by a
binding that wants none. Reads as `device` and `input` beside it do, and a mod patches the one field.
(b) *Four true-or-false fields*: four lines in every def that wants none of them, and no way at all to say
"the key this machine's shortcuts use". (c) *One packed number*: unreadable in a file a player edits.
For the clash on one key: the binding naming the most held modifiers acts alone (chosen, and what Shift+Tab
needs), against letting every match act, which would move the focus both ways in one frame.
**Sources:** The repo's own def files (`testmods/packs/testpack-bindings-base/defs/bindings.json`), where
every field is one plain value; SDL3's `SDL_Keymod` page (https://wiki.libsdl.org/SDL3/SDL_Keymod), read for
the folded masks (`SDL_KMOD_SHIFT` is either Shift key), which is where "left and right count the same"
comes from. Measured: the fast suite's allocation test over 1,024 frames with a key carrying two bindings and
a modifier held reports 0 bytes.
**Chosen:** (a), with the walk order worked out once at load (`_byInput`), so resolving a frame is still one
pass and still allocates nothing. A binding with no list acts whatever else is held, so every binding file
already committed loads and behaves as before.

### Decision: What are the modifiers called, and what is the cross-platform one called? (T3, 2026-12-23)
**Options:** (a) *`shift`, `control`, `alt`, `gui`, `shortcut`* (chosen). (b) SDL's own spellings
(`ctrl`, `gui`): `ctrl` is an abbreviation where nothing else in these files abbreviates. (c) GTK's
(`<Ctrl>`, `<Meta>`, `<Super>`, `<Primary>`): `primary` already means a mouse button here. (d) Electron's
`command-or-control`: names two keys for one idea and is the longest of them.
**Sources:** https://wiki.libsdl.org/SDL3/SDL_Keymod (folded masks `SDL_KMOD_SHIFT`, `SDL_KMOD_CTRL`,
`SDL_KMOD_ALT`, `SDL_KMOD_GUI`; no cross-platform name, and the GUI comment calls it "often the Windows
key"); https://docs.gtk.org/gtk4/func.accelerator_parse.html (`<Shift>`, `<Ctrl>`, `<Alt>`, `<Meta>`,
`<Super>`, `<Hyper>`, with `<Primary>` resolved by a platform call rather than listed on the page);
Electron's accelerator and keyboard-shortcut docs, which spell the cross-platform one `CommandOrControl` /
`CmdOrCtrl` and map it to Command on macOS and Control on Windows and Linux.
**Chosen:** (a). `gui` follows the engine's own key names (`Key.LeftGui`), where `command` is wrong on
Windows and `super` wrong on macOS; `shortcut` is the plainest name for the idea Electron spells
`CommandOrControl`. Lower case, as the `device` field's names are: both are a closed engine set, not a name
read off an input enum.

### Decision: Which keys do the navigation defaults bind? (T3, 2026-12-23)
**Options:** (a) *What every desktop already does* (chosen). (b) A scheme of our own: no gain, and a player
would have to learn navigation keys for this game alone.
**Sources:** The W3C's ARIA Authoring Practices, read this session for the three widgets this goal navigates.
Listbox (https://www.w3.org/WAI/ARIA/apg/patterns/listbox/): Down and Up move the focused option, Home and
End reach the first and last and are "strongly recommended for lists with more than five options", Space
acts. Tabs (https://www.w3.org/WAI/ARIA/apg/patterns/tabs/): Left and Right move between tabs and wrap,
Home and End reach the first and last, "Space or Enter: Activates the tab", and Tab moves focus *into* the
strip and then *out* of it rather than between tabs. Grid (https://www.w3.org/WAI/ARIA/apg/patterns/grid/):
the four arrows move one cell, Page Up and Page Down move "an author-determined number of rows", Home and End
reach the row's ends, Escape "restores grid navigation", and the whole grid is one tab stop - "Only one of
the focusable elements contained by the grid is included in the page tab sequence."
**Chosen:** Tab and Shift+Tab between widgets; the four arrows inside one; Home and End to its first and
last; Page Up and Page Down by a screenful; Return, KeypadEnter and Space to act; Escape to leave. Twelve
actions over fourteen bindings. The keypad's Enter is included because it is the same key to a player.

## T3 (2026-12-23): bindings carry modifiers, and the navigation keys ship as a data pack

**What changed.** `InputBindingDef` gained an optional `Modifiers` list, read and checked by the loader
(`InputBindings.Load.cs`) against the five names in `InputBindings.Modifiers.cs`. Resolving a frame now walks
the bindings gathered by the input they are on (`_byInput`, built at load), so the binding naming the most
held modifiers is the only one that acts on that input. The default navigation keys ship as
`packs/economicon.ui`, an ordinary data pack with its own ID, and `testmods/packs/testpack-ui-rebinding-mod`
is a data mod that patches one of its bindings onto another key, adds one of its own with a modifier and
removes one.

**Routine choices.** The pack's folder sits at `packs/economicon.ui`, a new folder at the root of the repo
rather than inside `src/Economicon.UI`: it is content the engine ships rather than one assembly's asset, it
mirrors `testmods/packs` where the mod that rebinds it lives, and any project copies it without taking a
reference on the UI assembly. The action IDs are the engine's own verbs (`economicon.ui:focus-the-next`,
`move-up-a-page`, `activate`, `cancel`), named so that none of them names a key, which is what lets the
guardrail test below scan for an action and a key named in one file.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 188.2s` (build 80.1s, fast tests 103.5s,
guard scan 4.6s; the 3 s per-test limit was not judged because other programs used 40% of the PC). 36 new
tests. The ones that carry the task:
`Action_TwoBindingsOnOneKeyWhereOneNamesShift_LeavesOnlyTheOneNamingShiftOnWhileShiftIsHeld` and its pair
with no Shift held (the rule Shift+Tab needs, both ways),
`Action_ThreeBindingsOnOneKeyWithTwoModifiersHeld_LeavesOnlyTheOneNamingBothOn`,
`Action_ABindingWithNoModifierFieldWhileShiftIsHeld_IsOnAsItIsWithNothingHeld` (what every binding file
written before the field must keep doing),
`Action_ABindingNamingShiftWhileTheRightShiftKeyIsHeld_IsOnAsItIsWithTheLeft`,
`Action_ABindingNamingTheShortcutModifierWhileThisMachinesShortcutKeyIsHeld_IsOn` and
`..._WhileTheOtherSystemsShortcutKeyIsHeld_IsOff` (the two together cover both sides of the macOS split
across the three systems CI runs),
`Action_ABindingOnAModifierKeyItself_IsOnWhileThatKeyIsHeld`,
`Action_AMouseBindingNamingShift_IsOnOnlyWhileAShiftKeyIsHeld`,
`Load_ABindingNamingAModifierTheEngineDoesNotRead_FailsOnTheLineOfTheModifiers`,
`Load_TheEnginesNavigationPackAlone_HasNoFaultAndBindsEveryNavigationAction`,
`Action_ShiftAndTabWithTheEnginesNavigationPackLoaded_MovesTheFocusBackAndNotOn`,
the twelve cases of `Action_TheKeyTheEnginesNavigationPackBindsItTo_IsPressed`,
`Action_TheKeyTheModPatchedMovingTheFocusOnOnto_MovesItWhereTheKeyItReplacedNoLongerDoes`,
`Action_TheBindingTheModAdded_IsOnTheKeyAndModifierTheModNamed`,
`Action_TheBindingTheModRemoved_IsOffOnThatKeyAndStillOnTheOtherKeyBoundToIt`, and
`NoFileTheEngineShips_NamesANavigationActionAndAKeyTogether`.

The existing `ModRebindingTests` and `InputBindingTests` pass unchanged, which is the proof that every
binding file already in the repo loads and behaves as before: all 227 tests of
`Economicon.Platform.WindowAndInput.Tests` are green.

The guardrail test was checked against a mutation rather than trusted: a file written into
`src/Economicon.UI` naming `economicon.ui:focus-the-next` and `Key.Tab` together makes it fail with
`src/Economicon.UI/MutationProbe.cs names 'economicon.ui:focus-the-next' and Key.Tab`, and the file was
deleted again.

**Speed.** `NextFrame_WithTheBoundActionsResolvedEveryFrame_AllocatesNothing` was extended rather than
duplicated: the burst now holds Control and E through every frame and the pack carries two bindings on E,
one of them naming Control, so the measured frames really run the modifier path. 0 bytes over 1,024 frames
after 64 warm-up frames.

**What I looked at, not only the tests.** The frame's input JSON out of the writer a frame report uses, with
the navigation pack loaded and Shift and Tab held:
`{"frame":3,...,"keys":{"held":["Tab","LeftShift"],"pressed":["Tab","LeftShift"],"released":[]},...,"actions":[{"id":"economicon.ui:focus-the-previous","held":true,"pressed":true,"released":false,"value":1}]}`
- both keys down, and the only action the frame fired is moving the focus back. Moving it on is absent,
which is the whole point of the modifier field. I also ran
`econ content ids packs/economicon.ui testmods/packs/testpack-ui-rebinding-mod --json`, which is where the
follow-up below came from.

**Notes for review.** `src/Economicon.Platform/PublicAPI.Unshipped.txt` changed: it declares the def's new
`Modifiers` property, which the public API analyzer makes a build error until it is declared.
`tests/Economicon.Platform.WindowAndInput.Tests.csproj` gained one `Content` line copying `packs/**` beside
the test, as the line above it already does for `testmods/packs`, so the navigation pack is on disk where a
game's load order would find it. `CommittedPackTests` and `TestPackNamesTests` gained the two new packs in
their lists; both tests exist so that a pack committed later is read the day it is written, and a new pack
belongs in them. No test was removed, skipped or loosened.

**Follow-ups noticed.**
- **`econ content` cannot read a binding def, so the engine's own navigation pack reports as broken.**
  `econ content validate packs/economicon.ui` answers with 17 `unknown-def-type` faults on a pack that is
  correct, because no module of `ModuleCatalog.OfTheEngine` registers `engine:input-binding`; only the
  input-frame bench scenario registers it, through a module of its own. The fix is a module in the engine's
  catalog, which is not T3's to make: the catalog's module IDs and versions are part of the content
  fingerprint, so adding one changes every fingerprint the engine prints. It costs nothing in this goal
  (nothing here reads bindings through `econ content`; the tests load the pack through `ContentLoad.Of` as a
  game does), but an agent checking the pack by hand is told a lie, so it should be its own change.
- **A binding whose modifier is let go reads as off but not as released.** `ActionState.WasReleased` is
  `_anyReleased && !Held`, and letting Shift go while the key it was held with is still down releases no key,
  so an action on Shift+key goes off without reading as released. `IsHeld` is right, which is all this goal
  reads, and `Action_TheModifierReleasedWhileTheKeyIsStillHeld_IsOffFromThatFrameOn` pins that. A game
  driving logic off `WasReleased` would want `Released = (_anyReleased || _heldLastFrame) && !Held`, which
  also changes what a taken pointer and an unplugged pad read as, so it is a change of its own.

### Decision: How does a navigation action reach `Economicon.UI`, which cannot read an `InputState`? (T4, 2026-12-23)
**Options:** (a) *A closed `NavigationAction` of the twelve moves in `Economicon.UI`, with the pack's action
IDs beside it in `NavigationActions`* (chosen). A host resolves its bindings as it does any other action,
hands each ID to `NavigationActions.TryOf` and tells the screen whatever came back
(`WidgetTree.Navigate`); the interface sees no key and holds no reference to the platform. (b) Hand the
widgets the `NamespacedId`s and let each compare them: a mod could then invent a navigation action ID, but no
widget would understand it, so nothing is gained, and every widget would compare text on the frame path with
no one place saying which actions are navigation. (c) Let `Economicon.UI` read `InputState`: refused by the
dependency rule - presentation sits above the platform (design section 3), and the interface would then have
to know the keyboard.
**Sources:** The repo's own shape, read this session: `PointerFrame` and `WidgetTree.ReportPointer` already
take a plain value a host builds per frame from the platform's input
(`src/Economicon.UI/WidgetTree.Pointer.cs:38`), and `TakenInput` is the answer going back
(`src/Economicon.Platform/TakenInput.cs`), so the pointer already crosses this boundary as data and nothing
new was needed for the keyboard to cross it the same way. `InputBindings` holds the modifier rule that picks
between two bindings on one key (`InputBindings.ReadOneInput`, from T3), so resolving an event belongs there
and not in the interface.
**Chosen:** (a), with one addition the repeats forced. `InputBindings.Action` answers what an action looked
like over a whole frame, which cannot tell one repeat of a held key from the next, and goal.md requires the
repeats to be the platform's own. So `InputBindings.TryAction(key, input, out action)` answers which action
one key event fires on that frame's held modifiers, by the same rule a frame's resolve uses, and a host
replays the frame's ordered buffer (`InputState.EventAt`) through it. A key press and three of the system's
repeats are four calls to `Navigate`, and the interface keeps no timer at all.

### Decision: Do the arrows wrap inside a widget? (T4, 2026-12-23)
**Options:** (a) *A list and a table stop at their ends; a strip of tabs wraps* (chosen). (b) Everything
wraps: a player holding the down arrow on a table of ten thousand rows would be thrown back to the top
without touching anything. (c) Nothing wraps, tabs included: the W3C's tab pattern says they wrap.
**Sources:** The W3C's ARIA Authoring Practices, read in T3 for these same three widgets: the tab pattern
("Left Arrow ... If focus is on the first tab, moves focus to the last tab") wraps and the listbox and grid
patterns do not. The page keys on a strip are not in that pattern at all, so browsers were read for them:
Chrome's own help page (https://support.google.com/chrome/answer/157179, read this session) lists "Jump to
the next open tab" as "Ctrl + Tab or Ctrl + PgDn" and "Jump to the previous open tab" as
"Ctrl + Shift + Tab or Ctrl + PgUp".
**Chosen:** (a). Rows stop at their ends, which is what every desktop list does and what keeps a long table
from jumping under a held key; tabs wrap both with the arrows and with the page keys, which is what both the
tab pattern and every browser's own strip do. Tab between widgets already wrapped (T2) and still does.

## T4 (2026-12-23): the keys inside a list, a strip of tabs and a table, with activate

**What changed.** `NavigationAction` names the twelve moves the keyboard makes and `NavigationActions` holds
the IDs the pack binds them by, so a host joins the two with `TryOf` and calls `WidgetTree.Navigate`.
`WidgetType.Navigate` is the hook a kind answers them on, so a widget kind a mod registers answers the same
twelve the engine's kinds do. A list and a table navigate through one implementation - `TableWidget` - which
moves the picked row through the order the table shows, pages by the rows its box holds, scrolls until the
row it reached is one the box shows, moves `FocusedColumn` sideways, and above the first row reaches the
strip of headers (`HeaderIsFocused`), where activating sorts by that column the same way a click on it does.
A strip of tabs chooses the tab beside the chosen one and wraps. A button answers activating, and a checkbox
toggles. In the platform, `InputBindings.TryAction` answers which action one key event fires, which is what
lets the system's own repeats drive the moves.

**Routine choices.** `Navigate` answers the widget that took the action, or `NoWidget`, which is what
`ReportPointer` already answers for a click: a button has no state of its own in this engine, so the widget
the call answers is the proof it was pressed, exactly as it is for a click. A widget answers true for an
action that is its own even where nothing moved (an arrow at the end of a list), so the key stays inside the
widget rather than falling through to the host; a list leaves the sideways arrows and activating alone,
because it has one column and no header, which is the table's own answer over that shape.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 163.0s` (build 42.3s, fast tests 105.6s,
guard scan 15.0s; the 3 s per-test limit was not judged because other programs used 38% of the PC). 60 new
tests. The ones that carry the task:
`Navigate_MoveToTheLastOfTenThousandRows_PicksTheLastRowAndLaysItOutOnScreen` and
`..._LaysOutOnlyTheRowsTheBoxShows` (the row reached is inside the box, and the layout after the move read at
most the cells of the rows the box shows plus one at each end),
`Navigate_ADownArrowHeldDownThroughAWholePage_PicksTheRowThatManyStepsOnAndShowsIt`,
`Navigate_MoveDownAPageOnATableOfTenThousandRows_MovesByTheRowsItsBoxShows`,
`Navigate_MoveUpAPageFromTheLastRow_ComesBackOneScreenfulAndShowsIt`,
`Navigate_MoveUpFromTheFirstRowOfATableWithHeaders_ReachesTheStripOfHeaders`,
`Navigate_ActivateOnTheFocusedHeaderOfTheSecondColumn_SortsTheTableByThatColumn` and
`..._TurnsTheSortRoundAsASecondClickDoes`,
`Navigate_MoveDownAfterSortingTheTableTheOtherWayRound_StepsOnFromThePickedRowsNewPlace`,
`Navigate_ActivateOnAFocusedButton_PressesThatButton`,
`Navigate_ActivateOnAFocusedCheckbox_TurnsItOn`,
`Navigate_MoveRightFromTheLastTab_WrapsRoundToTheFirst`,
`Navigate_MoveDownAPageOnAFocusedStripOfTabs_ChoosesTheTabBesideTheChosenOne`,
`Navigate_MoveUpFromTheFirstRowOfAList_StaysOnItRatherThanWrapping`,
`Navigate_AMoveOnAFocusedListOfNoRows_LeavesNoRowPicked`, and in the platform
`TryAction_AKeyTwoBindingsAreOnWhileTheModifierOfOneIsHeld_NamesTheActionNamingThatModifier` with its three
pairs.

The repeats are proven in a running host, not in the interface alone:
`TheKeyBoundToMovingDownHeldDownForThreeRepeats_MovesTheListOneRowPerRepeat` injects one press and three of
SDL's own repeats inside one frame and the list is on row 3;
`TheKeyBoundToMovingDownHeldOverTwoFramesOfRepeats_KeepsMovingTheList` carries a held key across frames; and
`AKeyHeldPastTheRowsTheListShows_LeavesTheRowItReachedInsideTheBox` shows the row a held key reached is one
the frame laid out. None of those tests names a key: each is read off the loaded bindings by
`InputBindings.TryKey`, so the pack is what decides them.
`TheKeyBoundToMovingTheFocusBackWithItsModifierHeld_MovesTheKeyboardBackAndNotOn` is the modifier half.
`TheActionsTheNavigationPackBinds_AreTheOnesTheInterfaceNavigatesBy` is the guardrail that the pack and the
interface name the same twelve actions; it was checked against a mutation rather than trusted (renaming
`cancel` to `cancel-it` in the interface fails it, and the rename was reverted).

**Speed.** `NavigationAllocationTests`: 0 bytes over 1,024 measured moves after 64 warm-up moves, each move
followed by the layout that answers it, for a down arrow held through a table of ten thousand rows, the same
through a list of ten thousand, a sideways arrow on a strip of tabs, Tab round the whole screen, and the page
keys and both ends of a *sorted* table (where the picked row's place is looked for in the order the table
shows rather than read off the row number). `TryOf_LookedUpOverAndOverAsAFramesKeysAre_AllocatesNothing`
covers the lookup a host does per key event.

**What I looked at, not only the tests.** The frame JSON out of the writer a frame report uses, from a
running host with a list and a checkbox on screen. After the key bound to moving the focus on:
`{"widgetsLaidOut":0,...,"focusedWidget":1}`. After one press of the down key and four of the system's
repeats: `{"widgetsLaidOut":1,"glyphRunsRebuilt":2,...,"focusedWidget":1}` - one widget laid out again, not
the screen - with the list on row 4, scrolled to 8, and the rows laid out being 2, 3 and 4, row 4 at
`Y = 8, Height = 4` inside a box `Height = 12`: the row the held key reached is the bottom row the frame
drew. After moving the focus on again and activating: `"focusedWidget":2` and the checkbox on.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt` declares the twenty members this task adds
(the action enum and its twelve values, the ID table, `WidgetTree.Navigate`, `WidgetType.Navigate` and the
table's two new properties), and `src/Economicon.Platform/PublicAPI.Unshipped.txt` declares
`InputBindings.TryAction`; the public API analyzer makes an undeclared public member a build error.
`tests/Economicon.Host.Tests/Economicon.Host.Tests.csproj` gained one `Content` line copying
`packs/economicon.ui` beside the test, as the line above it already does for the binding test pack, so the
screen the keyboard tests drive binds its keys from the engine's own pack and not from code. The two
"test removed or renamed" notes the check still lists are T2's, already explained in its entry. No test was
removed, skipped or loosened in this task.

**Follow-ups noticed.**
- **A table scrolled into view is measured against its own box, not the clip over it.** `ScrollToShow` brings
  the row inside the box the rows were laid out in, which is what `ClampedToTheSource` and the wheel's limit
  already use. A table inside a scroll container that clips it shorter than itself could therefore scroll a
  row into its own box and still have it clipped away. Nothing this goal builds nests a table that way, and
  the fix wants the clip carried into the widget rather than only into its layout, so it is its own change.
- **Where the keyboard sits inside a widget is not in any JSON yet.** The frame report names the focused
  widget; the picked row, the chosen tab and the focused column are public on the widgets but reach no CLI
  output. Reading and driving widgets by ID is `m5-ui-control`, which goal.md lists as out of this goal, so
  this belongs there rather than as a report of its own here.
- **`TryAction` answers one action per key.** Where two bindings name as many held modifiers as each other on
  one key, a frame's resolve fires both actions and `TryAction` answers the first the packs declared. Nothing
  in the engine binds two navigation actions to one key with the same modifiers, and a host only navigates by
  what it answers, so no case in this goal reaches it; a game that wants every action of a key event would
  want it to answer a run rather than one.

### Decision: How does a caret position become an x on screen? (T5, 2026-12-23)
**Options:** (a) *Walk the characters before the caret and add up kerning and advance, by the same rule the
layout's pen uses* (chosen: `TextLayout.PenAfter`). (b) Read the x off the glyph the layout wrote for that
character. (c) Lay the text before the caret out again and take `LaidOutText.Width`.
**Sources:** An experiment over the repo's own committed font (Syncopate, laid out at 32 px through
`TextLayout.Of`) this session, printing what the layout reports per run:

| text | UTF-16 units | glyphs written | width | glyph positions |
|------|--------------|----------------|-------|-----------------|
| `e` | 1 | 1 | 30 | g70@x0 |
| `e` + U+0301 | 2 | 1 | 63 | g70@x0 |
| `a b` | 3 | 2 | 69 | g66@x0, g67@x41 |
| U+1D400 | 2 | 0 | 33 | none |
| `A` U+1D400 `A` | 4 | 2 | 87 | g34@x0, g34@x60 |

(b) is impossible: there is no index from a character to a glyph. A space writes no glyph at all (`a b` is
three characters and two glyphs), a glyph the face draws nothing for writes none either (U+1D400 is two
characters, one advance of 33 px and no glyph), and a combining mark the face lacks writes none while still
advancing the pen 33 px. The glyph buffer holds what a renderer must draw, nothing else, and `LaidOutGlyph`
is `(Glyph, X, Y)`, so no entry says which character it came from. (c) is wrong at a space: `LaidOutText.Width`
is "the pen after that line's last glyph that was not a space", so the caret after a typed space would sit
before it, and it costs a whole layout and a glyph buffer per query besides.
**Chosen:** (a). `TextLayout.PenAfter(text, face, pixelSize)` adds kerning and advance per code point, which is
exactly what `TextPen.Place` does to the pen for a space and for every other glyph alike. It needs no buffer,
allocates nothing and is O(characters before the caret), which a 256-unit field bounds.
`PenAfter_TextThatEndsInAGlyph_IsTheWidthTheLayoutReports` holds the two answers to each other over runs whose
pairs kern both ways, and fails if the kerning's sign is flipped (checked against that mutation this session);
`PenAfter_EachPrefixOfARunOfText_IsWhereTheLayoutPutThatGlyph` maps each prefix onto the layout's own glyph x.

### Decision: What is one caret step over a combining mark and over a character above the basic plane? (T5, 2026-12-23)
**Options:** (a) *One step is one .NET text element* (chosen), using
`StringInfo.GetNextTextElementLength(ReadOnlySpan<char>)`. (b) Hand-written rules: step over a surrogate pair
as one, and over the combining categories (Mn, Me, Mc) with the character before them. (c) One step is one
UTF-16 unit, which is what an index into the buffer naturally is.
**Sources:** A second experiment this session, over .NET 10's own answer:

| text | UTF-16 units | next text element |
|------|--------------|-------------------|
| `e` + U+0301 | 2 | 2 |
| `e` + U+0301 + U+0308 | 3 | 3 |
| U+1D400 | 2 | 2 |
| a lone high surrogate | 2 | 1 |
| an emoji joined by zero-width joiners | 8 | 8 |
| a flag of two regional indicators | 4 | 4 |
| CR LF | 2 | 2 |
| `ab` | 2 | 1 |

and the measurement beside it: 1,024 walks of a mixed run after 64 warm-up walks allocated **0 bytes**, so
.NET's segmentation is managed code over the span and not a call into ICU with a string behind it. (c) is what
goal.md rules out directly (*Risks*, "Clusters": caret steps follow whole text elements) - Left would land
between the two halves of a surrogate pair, and Backspace would leave half a character in the buffer. (b)
would mean carrying a subset of UAX #29 by hand and would still land inside an emoji made of joiners, which
the table above shows .NET already handles.
**Chosen:** (a). The caret follows whole text elements, so a step over U+1D400 moves two units, a step over a
letter with two marks moves all three, and Backspace takes the lot. The word steps walk text elements too and
classify by the first code point of each, so a combining mark is never a word boundary of its own
(`Move_AWordStepOverACharacterWithACombiningMark_NeverLandsBetweenTheTwo`). A lone surrogate is a text element
on its own, so a caret in broken text still makes progress rather than sticking. The trade-off taken: where
the face has no glyph for part of an element the layout still draws one advance per code point, so one caret
step can cover several drawn cells (an emoji of joiners is 8 units, 1 step and 4 advances). That is what every
desktop field does - the caret follows the character a person sees, not what the font happened to fall back
to - and it is what goal.md asks for.

## T5 (2026-12-23): the text editing model - caret, selection, word steps and the 256-unit limit

**What changed.** `EditableText` is the text a field holds and everything the keyboard does to it, with no
widget and no window behind it: one `char` buffer allocated when the field is built (1 to 256 UTF-16 units,
`MostCharactersAFieldHolds`), the caret, the other end of the selection, and how far the text is scrolled.
`CaretStep` names the six moves - left, right, word left, word right, to the start, to the end - and `Move`
takes each either extending the selection or dropping it. `Insert` puts typed text, a composition or a paste
in where the caret stands, in place of whatever was selected; `DeleteBack` and `DeleteForward` are Backspace
and Delete; `SelectAll` selects everything; `Copy`, `Cut` and `Paste` go through T1's `Clipboard`.
`CaretInPixels` and `ScrollToShowTheCaret` turn a caret position into pixels and keep it in view.
`TextLayout.PenAfter` is the new piece in the layout that makes that possible (first decision above).

**Routine choices.** Chose a `Clipboard` parameter on `Copy`, `Cut` and `Paste` over a clipboard of the UI's
own: `Economicon.UI` already sits above `Economicon.Platform` through `Economicon.Render`, both are the
presentation layer (design section 3), and `Clipboard` is an abstract class with no SDL type on it, so a
second abstraction would only be a second name for the same thing. Chose to strip line breaks out of what is
put in over cutting the text at the first break: the HTML specification's value sanitization for a one-line
text input is "strip newlines from the value", so pasting two lines into a field keeps both lots of text
rather than losing the second. Chose to refuse everything after the first character that does not fit, rather
than skipping it and taking a narrower one after it, so text never arrives out of order; a character of two
units with one unit of room left goes in neither half. Chose a word step of three kinds - spaces, letters and
digits, and everything else - over two, which is what Windows' own fields and every code editor do, so
`one.two` is three words rather than one. Chose to split the model across `EditableText.cs` and
`EditableText.Caret.cs` because it passed the 400-line limit the guard scan holds files to.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 131.5s` (build 35.5s, fast tests 85.1s,
guard scan 10.8s; the 3 s per-test limit was not judged because other programs used 37% of the PC). 66 new
tests. The ones that carry the task:
`Insert_TheWholeOfWhatAFieldHoldsAndOneMore_StopsAtTwoHundredAndFiftySix`,
`Insert_MoreThanTheFieldHolds_KeepsWhatFitsAndRefusesTheRest`,
`Insert_IntoAFullFieldWithOneUnitLeftAndACharacterOfTwoUnits_TakesNeitherHalf`,
`Insert_ALineBreakInTheTextPasted_PutsNoSecondLineInTheField` and
`Paste_TextWithLineBreaks_PutsNoSecondLineInTheField`,
`Insert_TheFieldsOwnText_IsRefused`,
`Move_RightOverACharacterOutsideTheBasicPlane_StepsOverBothOfItsUnits` with its left-hand twin,
`Move_RightOverACharacterWithACombiningMark_StepsOverTheMarkToo` and
`Move_LeftOverACharacterWithTwoCombiningMarks_StepsOverAllThree`,
`Move_AWordStepOverACharacterWithACombiningMark_NeverLandsBetweenTheTwo`,
`Move_WordRight_ReachesTheStartOfTheNextWord` and `Move_WordLeft_ReachesTheStartOfTheWordBefore` with their
seven cases each, `Move_ExtendingTheSelectionThenNot_KeepsTheAnchorThenDropsIt`,
`Move_WithoutExtendingWhileSomethingIsSelected_CollapsesToThatEndOfIt`,
`Move_ExtendingBackOverTheAnchor_SelectsTheOtherWayRound`,
`SelectAll_OnAFieldWithText_SelectsEverythingAndLeavesTheCaretAtTheEnd`,
`DeleteBack_OverACharacterOfSeveralUnits_TakesTheWholeCharacter` over both cases,
`Cut_WithSomethingSelected_PutsItOnTheClipboardAndTakesItOutOfTheField`,
`Paste_MoreThanTheFieldHolds_KeepsWhatFitsAndRefusesTheRest`,
`ScrollToShowTheCaret_TextWiderThanTheFieldWithTheCaretAtItsEnd_ScrollsTheCaretIntoView`,
`..._TheCaretBackAtTheStartOfWideText_ScrollsBackToTheLeftEdge`,
`..._ACaretAlreadyInView_LeavesTheScrollWhereItWas` and
`..._TextCutBackToLessThanTheField_LeavesNoEmptyGapOnTheRight`. Every clipboard test holds an
`InMemoryClipboard`, so none of them touches the PC's own.

Two guardrails were checked against a mutation rather than trusted: flipping the sign of the kerning in
`PenAfter` fails five pen tests, and stepping one UTF-16 unit instead of one text element fails the four
cluster tests (`Move_RightOverACharacterOutsideTheBasicPlane_...`,
`Move_RightOverACharacterWithACombiningMark_...`, `Move_AWordStepOverACharacterWithACombiningMark_...` and
`DeleteForward_OverACharacterOutsideTheBasicPlane_...`). Both mutations were reverted.

**Speed.** `EditableTextAllocationTests`: 0 bytes over 1,024 measured runs after 64 warm-up runs, for typing a
character and taking it back; for all six caret steps over text holding a combining mark and a character above
the basic plane; for the caret walking end to start of a full 256-unit field with the scroll following it; and
for selecting everything and retyping over it. Copy and paste are left out of the measurement, because the
clipboard is a `string` and goal.md allows those to allocate.

**What I looked at, not only the tests.** A field 24 units long and ten characters wide, driven through a
run of real edits and printed after each one (the field has no screen until T6, so this is the model's own
state rather than a frame report):

```
typed "grain depot"           {"text":"grain depot","length":11,"caret":11,"caretInPixels":88,"scrollInPixels":8}
typed a marked letter and one above the plane
                              {"length":15,"caret":15,"caretInPixels":112,"scrollInPixels":32}
word right                    {"caret":6,"caretInPixels":48,"scrollInPixels":0}
word right, selecting         {"caret":13,"selected":"depoté","caretInPixels":104,"scrollInPixels":24}
cut (clipboard now "depoté")  {"text":"grain 😀","length":8,"caret":6,"scrollInPixels":0}
end, then paste               {"text":"grain 😀depoté","length":15,"caret":15,"caretInPixels":112}
paste past the limit          {"text":"grain 😀depotéa very lo","length":24,"caret":24,"scrollInPixels":104}
```

Three things in that run are the task's own. The 15 units at 112 pixels is the mismatch the first decision is
about: 15 UTF-16 units are 14 advances, because the mark and the character above the plane each cost fewer
glyph cells than units. The selection ending at 13 is the second decision: the word step stopped past the
combining mark rather than at 12, between the `e` and its mark. And the paste refused 23 of the 32 non-break
units the clipboard held, keeping the nine that fit in order and dropping no line break into the field.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt` declares the 27 members this task adds
(`EditableText` and its 20, `CaretStep` and its six values, and `TextLayout.PenAfter`); the public API
analyzer makes an undeclared public member a build error. The two "test removed or renamed" notes the check
still lists are T2's, already explained in its entry. No test was removed, skipped or loosened here.

**Follow-ups noticed.**
- **A caret at the very end of wide text sits on the field's right edge, not a pixel inside it.**
  `ScrollToShowTheCaret` keeps `CaretInPixels - ScrollInPixels` inside 0 to the width inclusive, so a caret at
  the end of text wider than the field lands exactly on the width. Whoever draws the caret (T6) has to reserve
  its line inside the field's own box rather than at that x; the model has no business knowing how wide a
  caret is drawn.
- **A field cannot yet be given a value.** The game's view has no way to put text in a field but to type it
  one insert at a time, and nothing reads a field back out as a command. Both belong with the widget (T6) and
  with whatever submits it, not with the model.
- **The model reaches no CLI output.** `econ` shows nothing of a field's text, caret or selection, because
  nothing is on a screen until T6 puts it there; T9's typing scene and `m5-ui-control` are where that lands.

### Decision: how a press turns into a caret position without measuring every prefix again (T6, 2026-12-23)
**Options:** (a) Ask `TextLayout.PenAfter` for each boundary of the text in turn, which is the one way T5
left from a character index to a pixel; it walks the text once per boundary, so a press in a full field walks
it 256 times. (b) Walk the text once and keep where the pen stood after every position, which a press then
reads. (c) Read the glyphs the layout wrote, which carries no character index at all and writes nothing for a
space (T5's first decision), so it cannot answer this.
**Sources:** The measurement below, on this PC, in the fast tier's Debug build. The face is `BoxFontFace`,
which kerns and has glyphs of several widths, over a field of 245 characters, in the shape a press dragging a
selection makes: one caret placement per frame.

| | Per drag frame |
|---|---|
| (a) a measurement per boundary | 2.637 ms |
| (b) one walk, then a read per boundary | 0.019 ms |

**Chosen:** (b), as `TextLayout.PenAfterEach`, with the buffer it fills allocated once with the field
(one `int` per character, 1 KB at the largest field). A drag is a per-frame path and 2.6 ms of a 6.9 ms frame
for one press is a hitch waiting to happen; the two agree over every boundary by test
(`PenAfterEach_EachBoundaryOfARunOfText_IsWherePenAfterPutsThatPrefix`), so the one way from an index to a
pixel is still one way.

## T6 (2026-12-23): the text field on the tree, the mouse selecting in it, and the keyboard claimed

**What changed.** `TextFieldWidget` is one widget of the new `engine:text-field` kind, registered beside the
engine's other kinds in the same registry a mod uses: it holds T5's `EditableText`, the face and size its
text is drawn in, whether it is enabled, and whether a press is dragging a selection out of it now. Its
`TextFieldType` lays the text out as one line (at exactly the width the text comes to, which is a width no
wrap can be taken at), draws the field's face, the selection behind the characters it covers, the text
scrolled by however far the caret needed, and the caret while the field holds the keyboard, all clipped to
the field's own edges. `TextFieldLooks` carries its colours, the caret's thickness and the double-click time;
`WidgetLooks.Neutral` fills them in. `EditableText` gained `Show` (the game's view puts a value in), `Changed`
and `TakeTheChange` (the data-binding hand-off `m5-data-binding` left to this goal), and `PlaceTheCaretAt`
and `SelectTheWordAt`, which turn a pixel into a caret position and into the word around it.

Two new members on the public widget kind carry the rest: `TakeThePointer`, offered the frame to the widget
holding a press from the frame it began in to the frame it comes up in (A10), and `TakesTheKeyboard`, which a
field answers true and which `WidgetTree.KeyboardIsTaken` reads. The tree also gained `FocusNothing` (Escape
in a field) and `LogicalAt`, which turns a pointer's pixels into the logical units a widget's content is laid
out in; `UiScale.LogicalAt` is the same for a position, beside `LogicalOf`, which is for a size and refuses
anything under one whole unit.

Claiming is one new member on `TakenInput`: `KeysTaken`, the keys the interface used over the frame, as a
`KeySet` (which `Economicon.Platform` already had and which is now public). A binding on a key in that set
reads as though nothing touched it, except a key held since before the interface took the keyboard, which
stays with the game until it is released - `InputBindings.Resolve` keeps that set itself, so a game writing
its own input step cannot forget the rule (A9). The whole keyboard is `KeySet.AddEveryKey`.

**Routine choices.** Chose to end a selection drag from the field's own `StartLayout`, which the tree calls
for every widget of the kind as a layout starts, over a "you lost the focus" call from the tree: the focus is
worked out as it is asked for (a widget disabled or hidden loses it with nothing called at all), so a push
would be wrong in exactly the cases the goal names. Chose to let the field treat the pointer being down
without a drag of its own under way as the press, rather than waiting to see the frame the button went down
in: a frame that releases one press and begins another is offered to the widget the release belonged to, and
a field whose press began in such a frame still places its caret on the next one.

**What is T7's and not this task's.** The caret keys, the clipboard keys and typing itself are the next task
(goal.md, *Approach*, item 6: "composition, clipboard and keyboard claiming in a running host"), so the field
answers Escape of the navigation actions and leaves the rest to the host. Nothing in `Economicon.Host`
changed, so its `PublicAPI.Unshipped.txt` did not either: the input step that fills `KeysTaken` is a game's
own code (the host assembly cannot see `Economicon.UI` at all), and the running-host proof is T7's first and
fourth acceptance items.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 96.4s` (build 34.9s, fast tests 55.9s,
guard scan 5.5s). 32 new tests. The ones that carry the task:
`WriteDrawList_AFieldShowingText_PaintsItsFaceAndThenTheText`,
`WriteDrawList_AFieldHoldingTheKeyboard_PaintsACaretWhereTheCaretStands` and its twin for a field without it,
`WriteDrawList_AFieldWithSomethingSelected_PaintsTheSelectionUnderThoseCharacters`,
`WriteDrawList_TextWiderThanTheFieldWithTheCaretAtItsEnd_PlacesTheRunLeftOfTheFieldsEdge` (which also holds
the caret inside the field's own box, the follow-up T5 left),
`WriteDrawList_ADisabledField_PaintsItInTheDisabledColours`,
`Show_AValueFromTheGamesView_LeavesTheFieldReadingAsUnchanged` and
`Insert_TypedTextAfterAValueWasShown_MarksTheFieldChangedUntilTheChangeIsTaken`;
`ReportPointer_APressInTheMiddleOfTheText_PutsTheCaretWhereItLanded`,
`..._APressInTheRightHalfOfACharacter_PutsTheCaretAfterThatCharacter`,
`..._ThePointerDraggedWhileTheButtonIsDown_ExtendsTheSelectionToWhereItIs`,
`..._TheButtonComingUpAfterADrag_EndsTheDragAndKeepsTheSelection`,
`..._ASecondPressInsideTheDoubleClickTime_SelectsTheWordUnderIt` with its twin past that time,
`..._ADoubleClickOnTheSpaceBetweenTwoWords_SelectsTheSpaceAndNeitherWord`,
`Navigate_CancelWhileTheFieldHoldsTheKeyboard_LeavesTheFieldWithNothingFocused`,
`Navigate_CancelWhileAPressIsStillDraggingASelection_EndsTheDrag`,
`LayOut_AFieldThatLostTheKeyboardWhileAPressWasDraggingASelection_EndsTheDrag`,
`ReportPointer_ADragInAFieldThatLostTheKeyboardMidDrag_ExtendsNothingMore`,
`KeyboardIsTaken_AFieldThenAButtonThenNothingFocused_IsTrueOnlyForTheField`; and in the platform,
`Resolve_WithTheWholeKeyboardTaken_SubmitsNoActionOnAKeyAndLeavesTheMouseAlone`,
`Resolve_WithOneKeyTaken_SubmitsEveryOtherKeysActionAsBefore`,
`Resolve_AKeyHeldSinceBeforeTheKeyboardWasTaken_KeepsActingUntilItIsReleased`,
`Resolve_AKeyTheGameKeptPressedAgainWhileTheKeyboardIsStillTaken_SubmitsNothing` and
`Resolve_AKeyHeldThroughTheClaimAndAfterIt_SubmitsItsActionOnceTheClaimIsOver`.

**Speed.** `TextFieldAllocationTests.RunFrame_PressingDraggingAndDrawingATextField_AllocatesNothing`: 0 bytes
over 1,000 measured frames after 20 warm-up frames, for a press, a drag, a release, a layout and a draw of a
field holding text wider than itself. The drag's own cost is the decision record above: 0.019 ms per frame on
a 245-character field.

**What I looked at, not only the tests.** `work/m5-keyboard-text-entry/pictures/text-field-with-a-selection.png`,
written by `TextFieldPictureTests` and opened: the numbered label, the field holding the keyboard with
`depot` behind a blue selection and the pale focus mark round it, and a second field beside it holding
neither. And one field driven through a run of pointer work, printed after each step (the field reaches no
CLI until T9):

```
shown                text=grain depot caret=11 selected=      scroll=4 changed=False selecting=False focused=-1
pressed at 24        text=grain depot caret=7  selected=      scroll=4 changed=False selecting=True  focused=1
dragged to 40        text=grain depot caret=11 selected=epot  scroll=4 changed=False selecting=True  focused=1
released             text=grain depot caret=11 selected=epot  scroll=4 changed=False selecting=False focused=1
double-clicked at 8  text=grain depot caret=5  selected=grain scroll=4 changed=False selecting=False focused=1
typed x over it      text=x depot     caret=1  selected=      scroll=0 changed=True  selecting=False focused=1
caret to the end     text=x depot     caret=7  selected=      scroll=0 changed=True  selecting=False focused=1
escape               text=x depot     caret=7  selected=      scroll=0 changed=True  selecting=False focused=-1
```

`keyboardTaken` follows `focused` exactly in that run: false before the press, true from the press to Escape,
false again after it. Three things in it are the task's own. The press at 24 pixels lands on caret 7 because
the text is 44 units wide in a 40-unit field and so starts 4 units left of it: a press is read against the
text and not against the box. The double click at 8 selects `grain` and not the space or `depot` beside it.
And `changed` goes true only when the player's own edit changes the text, not when the view showed a value.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt` declares the 46 members this task adds
(the field widget and its kind, the looks, the five on `EditableText`, `TextLayout.PenAfterEach`, the tree's
three and the kind's two); `src/Economicon.Platform/PublicAPI.Unshipped.txt` declares `KeySet`, its six
public members and `TakenInput.KeysTaken`, which is how an interface says what it took of the keyboard. The
public API analyzer makes an undeclared public member a build error. The two "test removed or renamed" notes
the check still lists are T2's, already explained in its entry. No test was removed, skipped or loosened here.

**Follow-ups noticed.**
- **A second press that begins in the frame a first one is released in reaches its widget a frame late.**
  The tree offers such a frame to the widget the release belonged to. The field is written not to care (it
  takes the pointer being down as the press), but a kind that reads `WentDown` itself would miss it.
- **`WidgetLooks.Neutral` is one property per kind of widget and is at the length limit.** The field's
  colours went into a private property of their own to keep it under it; the next kind added will want the
  same, and the whole neutral look would read better as one property per kind.
- **A field cannot yet be driven by widget ID or read from the CLI.** `m5-ui-control` and T9's scene are
  where that lands, as T5's entry already noted.

## T7 (2026-12-23): typing, composition, the clipboard and the keyboard claim in a running host

**What changed.** Three layers meet here.

In `Economicon.Platform`, a host with no window can now be typed into: the windowless `InjectedInput` takes
the `App` the queue belongs to (it needs its text arena), and the pump keeps a text event that names no
window while still gating one that names a window on that window having asked for text. `TakenInput` gained
`TextIsBeingTyped`, which is how an interface says a field is being typed in.

In `Economicon.Host`, `GameHost` reads that each frame and starts text input on its window while it is true,
stopping it the moment the player leaves the field; `GameHost.TextInputStarted` reports what it did. An
offscreen host has no window, so it neither starts anything nor fails.

In `Economicon.UI`, `EditAction` and `EditActions` are the fourteen edits a field is corrected with - selecting
with the arrows, the word steps, Backspace and Delete, select all, copy, cut and paste - read exactly as the
navigation moves are (A12). `WidgetTree` gained `Type`, `Compose` and `Edit`, each of which reaches the one
widget that reads the keyboard itself and no other, and `WidgetType` gained the three members behind them, so
a widget kind a mod registers reads text the way the engine's field does. `TextFieldWidget` answers all of
them: the plain arrows, Home and End move the caret, every edit does what its name says, and typed text goes
in where the caret stands. `EditableText.Composition.cs` is the composition: `Compose`, `IsComposing`,
`Composition` and `AbandonTheComposition`, held in the field's own text as the characters it will become
(A13). The engine's pack gained `defs/editing.json`, the fourteen keys (A14).

**Routine choices.** Chose to let a key that moves the caret end a selection the pointer was still dragging
out, because the player has gone back to the keyboard. Chose to end a composition before any edit of the
player's own rather than editing inside it: an input method composes against the text as it stands, so
deleting half of what it is still holding would leave the method and the field disagreeing. Chose to abandon a
composition from the field's own `StartLayout`, where T6 already ends a selection drag for the same reason:
the focus is worked out as it is asked for, so nothing pushes a "you lost it" call.

### Decision: where a composition lives while an input method is still composing (T7, 2026-12-23)
**Options:**
- *(a) In the field's own text, with the field remembering which run of it is the composition.* The layout,
  the scroll, the caret, the selection and the drawing all show it with no second path. A game's view that
  reads the field's value mid-composition sees a half-formed word, so `IsComposing` is there to be read.
- *(b) A second buffer, laid out and drawn beside the text.* The value a view reads is never half-formed, but
  five paths through the field each gain a composition case and the field carries a second buffer.
**Sources:** SDL's own reference input-method demo, `test/testime.c`, keeps the composition as one string it
*overwrites* on every `SDL_EVENT_TEXT_EDITING` (`SDL_strlcpy(ctx->markedText, event->edit.text, ...)`, not a
concatenation) and clears it when text is committed (`/* After text inputted, we can clear up markedText
because it is committed */ ctx->markedText[0] = 0;`), appending the committed text to its own buffer
(https://raw.githubusercontent.com/libsdl-org/SDL/main/test/testime.c). `SDL_SendEditingText` in
`src/events/SDL_keyboard.c` keeps no composition state of its own and forwards whatever the platform backend
passed, so "each event replaces the last" is the demo's contract and not something SDL enforces
(https://raw.githubusercontent.com/libsdl-org/SDL/main/src/events/SDL_keyboard.c). The wiki pages for
`SDL_TextEditingEvent`, `SDL_TextInputEvent` and `SDL_StartTextInput` say what the two numbers mean and that
text input must be started per window, but say nothing about replacing or committing
(https://wiki.libsdl.org/SDL3/SDL_TextEditingEvent, https://wiki.libsdl.org/SDL3/SDL_TextInputEvent,
https://wiki.libsdl.org/SDL3/SDL_StartTextInput).
**Chosen:** (a). It is the shape SDL's own demo uses, and it reaches the player's eyes through paths the field
already had. The one cost - a view can read a half-formed word - is answered by `IsComposing` rather than by a
second buffer and five more branches.

The same page fixed a unit: "The start cursor is the position, in **UTF-8 characters**, where new typing will
be inserted into the editing text" (`SDL_TextEditingEvent`). The first version of `Compose` read that caret as
UTF-16 units, which is the same number for the Japanese and Chinese characters a method usually composes and
wrong for anything above the basic plane. It now steps that many whole characters, as every other caret
position in a field does (`Compose_WithACaretOverCharactersOfTwoUnitsEach_CountsThemAsTheMethodDoes`).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 193.5s` (build 95.9s, fast tests 91.2s,
guard scan 6.4s; the 3 s per-test limit was not judged because other programs used 35% of the PC). 58 new
tests. The ones that carry the task:

In a running host, which is the task's own proof -
`NextFrame_ACharacterTypedIntoAField_ShowsTheCaretMovedOnInThatFramesPixels`,
`NextFrame_AFrameCarryingOnlyText_IsCountedAsAPumpedFrame` (the gap goal.md listed under *Missing on main*,
closed by T1 and read here),
`NextFrame_TheFocusMovedOffAFieldByTab_TakesTheCaretOutOfThatFramesPixels`,
`NextFrame_AnInjectedComposition_ShowsWhatIsBeingComposedInThatFramesPixels`,
`NextFrame_TheTextAMethodCommits_ReplacesTheCompositionItWasShowing`,
`NextFrame_TheFocusLeavingAFieldMidComposition_LeavesNoHalfComposedTextInIt`,
`NextFrame_APasteFromTheClipboard_PutsItInTheFieldInThatFramesPixels`,
`NextFrame_BackspaceInAFieldOfText_TakesACharacterOutInThatFramesPixels`,
`NextFrame_AFieldHoldingTheKeyboardInAnOffscreenHost_StartsNoTextInputAndFailsNothing` and
`NextFrame_AKeyBoundToACommandWhileAFieldHoldsTheKeyboard_GivesNoOrderUntilTheFieldIsLeft` (the W of "wheat"
is a letter and not an order to walk: two presses of the key, one order, read at the session's own door).

On the screen without a window - `Type_IntoTheFieldThatHoldsTheKeyboard_PutsTheTextInWhereTheCaretStands`,
`Type_WhileAWidgetThatDoesNotReadTheKeyboardHoldsIt_ReachesNoWidget`,
`Type_WithNothingAtAllFocused_ReachesNoWidget`, `Type_OverASelection_PutsTheTextInPlaceOfIt`,
`Navigate_TheLeftArrowInAField_MovesTheCaretOneCharacterAndStaysInTheField`,
`Navigate_HomeThenEndInAField_ReachesEachEndOfTheText`,
`Navigate_AKeyAFieldHasNothingToDoWith_IsLeftToTheHost` over its five cases, the eight `Edit_...` tests for
the caret moves and word steps, `Edit_DeleteBack_...`, `Edit_DeleteForwardFromTheStart_...`,
`Edit_CopyThenPasteAtTheStart_PutsTheSelectionInAgain`, `Edit_Cut_...`,
`Edit_AnyEditWhileAPressIsStillDraggingASelection_EndsTheDrag`,
`Compose_WhatAnInputMethodHasSoFar_ShowsItInsideTheField`,
`Compose_ASecondTime_ReplacesWhatTheMethodLastComposed`,
`Compose_WithACaretOverCharactersOfTwoUnitsEach_CountsThemAsTheMethodDoes`,
`Compose_WithACaretPastTheWholeComposition_LeavesItAtTheEndOfWhatWentIn`,
`Type_WhileAMethodIsComposing_PutsTheCommittedTextInPlaceOfTheComposition`,
`Compose_WithNothingAtAll_EndsTheCompositionAndLeavesNoneOfItBehind`,
`LayOut_AFieldThatLostTheKeyboardMidComposition_HoldsNoneOfTheHalfComposedText`,
`Navigate_CancelMidComposition_LeavesTheFieldWithNoneOfTheHalfComposedText` and
`Edit_DeleteBackMidComposition_TakesTheCompositionOutAndThenEditsTheTextItself`. Every clipboard test holds an
`InMemoryClipboard`, so none of them touches the PC's own.

The action table - the seven `EditActionTests`, among them
`TryOf_TheIdOfEveryAction_AnswersThatActionBack`,
`IdOf_AnEditingAction_IsNeverTheIdOfANavigationAction` and
`TryOf_LookedUpOverAndOverAsAFramesKeysAre_AllocatesNothing`. And in the platform,
`TypeText_FromAnInjectionWithNoWindow_ReachesTheFrameAllTheSame`.

Two guardrails were checked against a mutation rather than trusted. Taking
`AbandonTheComposition` out of the field's `StartLayout` fails
`LayOut_AFieldThatLostTheKeyboardMidComposition_...` and
`NextFrame_TheFocusLeavingAFieldMidComposition_...`; making the pump drop a text event that names no window
fails `TypeText_FromAnInjectionWithNoWindow_...`, `NextFrame_ACharacterTypedIntoAField_...` and
`NextFrame_AnInjectedComposition_...` while leaving the paste test green, which is right: a paste arrives by
key and not by text. Both mutations were reverted.

**Speed.** `NextFrame_TypingAndMovingTheFocusEveryFrame_AllocatesNothing`: 0 bytes over 200 measured frames
after 20 warm-up frames, each frame carrying a character of typing and a move of the focus through a running
host that lays the screen out, writes its draw list and draws it.
`Compose_AnInputMethodsCompositionGrowingAndCommitting_AllocatesNothing`: 0 bytes over 1,024 measured runs
after 64, for a composition growing a character at a time and then committed. Copy and paste are left out of
both, which goal.md allows to allocate.

**What I looked at, not only the tests.** A field in a running host, driven through a whole run of typing, the
editing keys, the clipboard and an input method, printed after each step:

```
clicked into the field       text=""        caret=0  selected=""   composing=False caretColumn=-1 changed=False focused=1 pumped=True
three quiet frames later     text=""        caret=0  selected=""   composing=False caretColumn=3  changed=False focused=1 pumped=False
typed "oat"                  text="oat"     caret=3  selected=""   composing=False caretColumn=15 changed=True  focused=1 pumped=True
backspace                    text="oa"      caret=2  selected=""   composing=False caretColumn=11 changed=True  focused=1 pumped=True
shift+home                   text="oa"      caret=0  selected="oa" composing=False caretColumn=3  changed=True  focused=1 pumped=True
copy                         text="oa"      caret=0  selected="oa" composing=False caretColumn=3  changed=True  focused=1 pumped=True
end, then paste              text="oaoa"    caret=4  selected=""   composing=False caretColumn=19 changed=True  focused=1 pumped=True
composing                    text="oaoaにほん" caret=5  selected=""   composing=True  caretColumn=23 changed=True  focused=1 pumped=True
the method commits           text="oaoa日本"  caret=6  selected=""   composing=False caretColumn=27 changed=True  focused=1 pumped=True
composing again              text="oaoa日本にほ" caret=8 selected=""  composing=True  caretColumn=28 changed=True  focused=1 pumped=True
tab away mid-composition     text="oaoa日本"  caret=6  selected=""   composing=False caretColumn=-1 changed=True  focused=2 pumped=True
```

`caretColumn` is read out of the picture the host submitted, not out of the field: it is the one column of the
caret's own colour in the frame's pixels, and -1 means no caret was drawn at all. Four things in that run are
the task's own. Typing moves the caret one advance along per character *in the pixels of the frame the
character arrived in*. The composition is in the field's text and in its picture while it lasts, with the
caret standing where the method said. The commit puts the committed characters in place of it. And tabbing
away mid-composition leaves the field holding exactly what it held before the method started, with no caret of
its own because the button now has the keyboard. The first line of the run is the host's very first frame,
before the device has drawn anything - which is what the harness's three settling frames exist for, and why
the second line is the first one to read a caret at all.

The windowed half of the second acceptance item cannot be a test: a windowed host needs a swapchain, and on
macOS a GPU device exists only on the process main thread, which the gate's tests do not own. It is a check in
the host smoke program instead, which CI runs with a hidden window on all three systems
(`dotnet run --project src/Economicon.RenderSmoke -- --host`). It printed `text input: started with the field
and stopped when it was left`, with a real window behind it, and its exit code fails the step otherwise.

**Notes for review.** Four lines, each a declared public API file: `src/Economicon.Platform` declares the
windowless injection's new constructor and `TakenInput.TextIsBeingTyped`, `src/Economicon.Host` declares
`GameHost.TextInputStarted`, and `src/Economicon.UI` declares the editing actions, the tree's three new
members, the widget kind's three and the four on the editing model. The public API analyzer makes an
undeclared public member a build error. The two "test removed or renamed" notes the check still lists are
T2's, already explained in its entry. Three tests of the pack's own contents changed because this task adds
fourteen bindings to that pack, and one fixture was renamed with them, from
`NavigationKeysStayInThePackTests` to `InterfaceKeysStayInThePackTests`, because it now holds the editing keys
to the same rule: `TheInterfacePack_IsOnDiskAndBindsEveryKeyItsActionsNeed`,
`TheActionsTheInterfacePackBinds_AreTheOnesTheInterfaceNavigatesAndEditsBy` and, in the platform,
`Load_TheEnginesInterfacePackAlone_HasNoFaultAndBindsEveryActionItOwns`. Each still holds the pack to the same
guarantee over a longer list; none was weakened. `TypeText_FromAnInjectionWithNoWindow_Throws` became
`TypeText_FromAnInjectionWithNoWindow_ReachesTheFrameAllTheSame`, which is the behaviour A11 changed. No test
was skipped or loosened.

**Follow-ups noticed.**
- **A composition that is abandoned leaves the field reading as changed.** The text goes back to what it was,
  but `Changed` stays true, so a game's view may submit a value the player never altered. Nothing in this goal
  reaches it (no view submits yet), and the fix is to remember whether the field was changed before the
  composition started.
- **A real input method has still never been tried.** CI proves composition by injection only, as goal.md
  (*Risks*) says it must. A check with a real method on the owner's PC stays a follow-up for the summary.
- **Which keys the editing actions are on is not readable from the CLI.** Neither are the navigation keys,
  which T3 and T4 left the same way, and a key-binding screen is out of this goal (*Scope*). The bindings are
  pack defs, so whatever reads a pack's defs reads them; nothing prints them as a player's key list.
- **`DrawnTableLoadTests.RunTick_FrameAfterFrameOverSortsAndScrolls_AllocatesNothing` is flaky on a busy PC.**
  It failed once here on 24 bytes allocated by a thread other than the frame's, and passed on its own and on
  every other run of the check, with nothing in this task touching the scene it drives. Worth watching: a
  budget that only holds on a quiet PC is wrong (workflow doc), and this one is not this goal's.
- **The claim is worked out at the start of a frame.** A field that gains the keyboard by Tab part-way through
  a frame does not claim that frame's remaining keys, and one that loses it part-way still claims them. One
  frame either way, and no test in the goal reaches it.

## T8 (2026-12-23): the number field

`engine:number-field` is a second kind on the widget tree, drawn, pointed at and typed in exactly as a text
field is. Its state, `NumberFieldWidget`, is a `TextFieldWidget` that reads the text it holds as one of the
engine's two exact numbers - a `long` or a `Fixed64` - inside a `NumberRange` built with the field. The player
types freely; after every edit the text is read, and a text that is not a number the range holds leaves the
field refused (`NumberRefusal`) with every character still in it. A view puts a value in with
`ShowTheWholeNumber` or `ShowTheStep` and reads it back from `WholeNumber` or `Step`.

**Evidence.** `GREEN in 324.3s` (build, fast tests, guard scan) with the picture test in. 34 tests over the
field itself and its kind: `NumberFieldTests` (shows and reads both kinds, the lowest `long`, the refusals,
two cultures) and `NumberFieldWidgetTests` (the faces, typing through the tree, Backspace back into range).
The refusal mark was seen failing first: with `TheFaceOf` painting the usual face,
`WriteDrawList_AFieldHoldingSomethingThatIsNoNumber_PaintsTheRefusedFace` and
`...AFieldHoldingANumberOverItsHighest...` gave `Expected: Rgba { Red = 9, ... } But was: Rgba { Red = 1, ... }`.
The step path and the range were seen failing the same way before they were written
(`Expected: AboveTheHighest But was: None`, `Expected: "1.5" But was: <string.Empty>`).
`RunFrame_TypingIntoANumberFieldAndDrawingIt_AllocatesNothing` proves 0 bytes over 1,000 frames that type a
digit, draw the refused field, take the digit off and draw it again.

**What I looked at, not only the tests.** `work/m5-keyboard-text-entry/pictures/refused-number.png`, drawn by
`NumberFieldPictureTests` through the real renderer at 420x150 in the neutral colours: three numbered rows,
"1 a number" holding 240 on the usual face, "2 letters" holding `12kg` and "3 too large" holding 10000, both
of those on the refusal face, with the focus mark round the second. There is no CLI verb that reads a widget
tree yet (that is `m5-ui-control`, out of this goal's scope), so the picture and the drawn pixels the test
reads out of it are what shows the kind working.

### Decision: what plain form does a number field read and write? (T8, 2026-12-23)
**Options:**
- *The engine's own number grammar (`Economicon.Core.NumberText`), culture-invariant.* It is what every
  content file is written in: a minus sign, digits, at most one point, no exponent and no group separators;
  every digit is read over whole numbers, so the same text is the same value on every machine, and it is the
  exact inverse of `Fixed64.ToString`. Already proven by `m1-fixed-math` and `m3-defs-binding` over generated
  texts and round trips.
- *`long.TryParse` and a decimal parse under `CultureInfo.InvariantCulture`.* Also language-independent, but
  it accepts forms the engine's files do not (`+5`, `1e3`, leading zeros, a point with nothing after it),
  gives no reason when it refuses, and would read a `Fixed64` through `decimal` or `double`, which does not
  round the way the engine's own reader does.
**Sources:** `src/Economicon.Core/NumberText.cs` and its fault list, `src/Economicon.Core/Fixed64.Display.cs`
(ten decimal places, the fewest that tell two values apart), `src/Economicon.Content/CanonicalText.cs` (a
`Fixed64` is written as the shortest decimal that reads back as the same value), and the goal's own decision
"Numbers do not follow the system language" (goal.md, *Decisions already made*).
**Chosen:** `NumberText`. A field now reads exactly what a modder may write in a file and writes exactly what
such a file holds: a whole number as its digits, a step as its ten places with the zeros a reader supplies
anyway dropped (`1.5`, `2`, `0`, `-1234.5`). One form for files and fields means a value copied either way
means the same thing, and the parser's faults are what the refusal below is built on. Proven under the
invariant culture and under one that writes a comma for the point, a point for the group and `!` for the
sign: the same text, the same value, the same refusals.

### Decision: how is a refused number marked? (T8, 2026-12-23)
**Options:**
- *The field's own face, in a colour of the look (`TextFieldLooks.RefusedBackground`).* One quad, nothing
  added to the draw list, no layout change, and it reads whether or not the field holds the keyboard. The
  neutral look's value is `74, 32, 32`, the one warm tone in it, as dark as the greys around it.
- *A bar along the field's bottom edge, the way a thickness-of-zero caret and focus mark are drawn.* It
  would need a second quad and a thickness, and the focus mark already runs along those edges at two logical
  units, so the mark would be hidden on the field the player is actually typing in - which is the field he
  has to be told about.
- *The text in a colour of its own.* The text is what the player is reading as he types; recolouring it moves
  his eye to the characters rather than to the field, and an empty refused field would show no mark at all.
**Sources:** the goal's own `Agents decide` list names this as ours; `src/Economicon.UI/WidgetLooks.cs` for how
the neutral look is built and for the thickness-of-zero convention; the picture above, which shows all three
fields side by side.
**Chosen:** the face. It is the one mark that is visible on an empty field, on a focused field under the focus
mark, and in a greyscale picture, and it costs nothing on the frame path. The refusal itself is also readable
without any look at all: `NumberFieldWidget.Refusal` says which of the four reasons it is, which is what a
view, a test or an agent reads.

**Routine choices.** The number field is a second registration of the one field kind rather than a widget type
of its own: a number field is drawn, pointed at, navigated and typed in exactly as a text field, and only its
state differs, so `WidgetTypes` registers `TextFieldType` under both IDs and `TextFieldWidget` answers an
internal `Refused` that `NumberFieldWidget` overrides. A separate ID rather than a flag on the text field, so
a screen read as data says which fields take numbers. A field holds at least `NumberRange.LongestText` (22)
characters and 32 by default, which leaves room to type a number too large to hold - a field that could not
hold one could never refuse one. The value a field answers while it is refused is the last number it read,
and a value the view shows is read at once, so a field edited into nonsense still answers the number it was
last given.

**Notes for review.** One new line in the check's list: `src/Economicon.UI/PublicAPI.Unshipped.txt` changed,
because the number field, its range, its two enums and the looks' refused colour are new public API and the
analyzer makes an undeclared public member a build error. The two "test removed or renamed" notes are T2's,
already explained in its entry; no test was removed, skipped or loosened in this task.

**Follow-ups noticed.**
- **A number field reads its text only when something asks.** The reading is lazy on the text's revision, so
  two edits with nothing reading in between leave the field answering the value it last read rather than the
  one in the middle. A frame reads it every draw and a shown value is read at once, so nothing in the goal
  reaches it; a field edited by a test or a tool with no draw between the edits would.
- **Two pre-existing tests are flaky on a busy PC**, both seen once here while other programs held about half
  the machine, both green on their own and on the next run of the check, and neither touched by this task.
  `Economicon.Cli.Tests.ServeCommandTests.Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole`
  failed with `System.IO.EndOfStreamException` at `ControlClient.Receive`: it gives the serve 400 ms to end
  before it reads the last answer. `SampleScene.Run.Tests.SampleSceneFailureTests.Run_WithNoPacksBesideIt_NamesTheContentAndWritesNoPicture`
  failed with `Access to the path '...\bin\Debug\net10.0\samples' is denied`: it moves that folder aside and
  back while something else still holds it. A check that only holds on a quiet PC is wrong (workflow doc), so
  both are worth a task of their own; neither is this goal's.

## T9 (2026-12-23): the typing scene, and a widget kind a mod types into

`typing-load` is a second drawn-interface scene beside `widgets-load`: the same screen of 2,000 widgets of
every kind, with a text field among them, with a character typed and the focus moved on every frame. The two
scenes now share one screen builder, `WidgetPanels`, which `WidgetsLoad.Screen.cs` became; nothing about the
pointer scene's own behaviour changed. The keys go the whole way round the system - the platform's own event
pump, the frame's ordered event buffer, the bindings the engine's `economicon.ui` pack declares, the field's
text, the layout and the draw - so what a frame costs here is answering a real keyboard and not a call
straight into the screen. `TestMod.Presentation` grew a kind of its own, `testmod:order-slip`, which takes
focus, takes the keyboard, reads text and composition, moves its caret by the navigation actions and deletes,
selects and pastes by the editing ones, all through the same `WidgetType` members the engine's field answers.

**Evidence.** `GREEN in 189.7s` (build, fast tests, guard scan) with 40% of the PC in other hands. Eleven new
tests: `TypingLoadTests` (the walk, the allocations, the report, the scene's shape, the two refusals) and
`GameHostTests.ModWidget` (Tab to the slip and type, the arrows and Backspace, a paste, Escape). Each new test
was watched failing before it passed, on the fault it is there for. With the frame's keyboard replayed on
every other frame and one object allocated per frame,
`RunTick_OverAWalkOfTheWholeScreen_TypesIntoTheFieldAndMovesTheFocusEveryFrame` gave
`Expected: 24 But was: 12` for the focus moves and
`RunTick_FrameAfterFrameOfTypingAndMovingTheFocus_AllocatesNothing` failed on the frame thread. With one
string written into the report,
`LastFrameJson_AfterAFrame_ReportsTheKeyboardAndCarriesNoTextOfAnyKind` failed on
`'typed' is a count and not text`. With the mod's kind answering that it does not take the keyboard, three of
the four mod tests failed. Each break was undone and the tests re-run green before the step was committed.

**What I looked at, not only the tests.** The scene's own JSON for the last frame of a 24-frame walk at 33
widgets, which the walk test prints:
`{"frame":48,"widgets":33,"panels":3,"focusedWidget":9,"focusStops":16,"eventsReceived":2,"eventsDropped":0,`
`"charactersTyped":49,"charactersTheFieldTook":4,"charactersInTheField":4,"focusMoves":49,"widgetsLaidOut":1,`
`"rowsLaidOut":18,"glyphRunsRebuilt":1,"uiDrawCalls":2,"hitTests":0,"staleSweeps":0,"glyphsDrawn":259,`
`"quads":67,"glyphRuns":49,"glyphs":259}`. Every value is a count: two events a frame and none dropped, one
widget laid out again (the field) and one glyph run rebuilt (its text), the whole screen in two draw calls,
and the focus standing on widget 9 of the sixteen the screen stops at. The mod's slip was read out of the
real pixels rather than out of its state: the caret column in the picture the host submitted stands at the
slip's inset on an empty slip and two advances further along after two characters, which is what says a mod's
own kind reached the frame. There is still no CLI verb that runs either scene; registering the typing scene
in `econ bench` is T10, held by goal.md (*Performance*).

### Decision: how does the typing scene get the widgets-load screen? (T9, 2026-12-23)
**Options:**
- *One screen builder both scenes use.* `WidgetsLoad.Screen.cs` moves out whole into `WidgetPanels`, which
  takes the tree, the face, the widget count and a delegate for the one widget a scene adds of its own. The
  panel shape, the extra labels, the row sources and the draw-list counts are then written once, so a change
  to the screen cannot leave the two scenes measuring different screens.
- *A second walk inside `WidgetsLoad`.* No refactor, but its two biggest methods (`BeforeTick`, `RunTick`)
  would each branch on which walk is running, and the class's own description - a pointer hovering another
  widget each frame - would hold for half of it.
- *A copy of the screen builder in the new scene.* Two hundred lines of panels, labels, sources and counts
  duplicated; the budget's screen would drift the first time one of the copies changed.
**Sources:** the existing scene and its tests (`src/Economicon.Cli/WidgetsLoad*.cs`,
`tests/Economicon.Cli.Rendering.Tests/WidgetsLoadTests.cs`, `WidgetsLoadCountTests.cs`), which passed
unchanged over the move but for the two constants that moved with it.
**Chosen:** one builder. The move was mechanical and the pointer scene's eight tests held it to the same
counts, so the screen the budget was measured on is provably the screen both scenes draw.

### Decision: what does a frame of the typing scene do? (T9, 2026-12-23)
**Options:**
- *A typed character and one forward move of the focus, every frame.* The heaviest frame the budget names, in
  every frame: text arriving, the bindings resolving a press, the focus leaving one widget and marking
  another, and the layout and draw that follow. The focus crosses the whole screen, so the cost of a move is
  paid on 2,000 widgets; the character lands in the field on the frames the walk is standing on it, which is
  once a lap (sixteen frames at the test's size, about a thousand at full size).
- *Typing and moving in turn, a phase of each.* The field would take every character of its phase, but no
  frame would carry both, so neither phase measures the frame the budget is about, and a measured run would
  have to be long enough to reach both phases.
- *Forward and back each frame, so the field keeps the keyboard.* Every character lands, but the focus never
  leaves the field's own neighbourhood, and moving the focus across the screen is then not measured at all.
**Sources:** the budget itself (goal.md, *Performance*: one row covering typing and moving the focus
together) and the host's own next-frame work, where one frame already carries both
(`WidgetScreen.TypeAndMoveTheFocusOverAFrame`, T7).
**Chosen:** both every frame. The measured frame is then the worst one, and the field being typed into once a
lap is what a player's own typing looks like on a screen he is also tabbing round. The report says how many
characters the field took and over how many stops, so a run that typed into nothing would be visible rather
than silently cheap.

**Routine choices.** The scene's own key is read off the pack once at start rather than per frame, as the
host's screen does. A frame's key is released at the end of the frame that answered it, which costs the next
frame nothing: a key going up is no event of the ordered buffer. The field holds the engine's default 256
characters and saturates rather than being cleared when full, because at full size a run never fills it and a
branch nothing reaches is worse than no branch. The mod's slip is a state class of its own over the engine's
public `EditableText` rather than a wrapper round `TextFieldWidget`, so what it proves is that a mod can
build a widget the player types into, not that it can re-use the engine's.

**Notes for review.** Two new lines in the check's list, both the declared public API, both the narrowest
change the work needed: `src/Economicon.UI/PublicAPI.Unshipped.txt` gains `EditableText.Revision`, because a
mod's widget kind cannot otherwise tell that a layout of its text is stale (A17 below), and
`testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` gains the order slip and its kind, which the analyzer
makes a build error until they are declared. `src/Economicon.Cli/Economicon.Cli.csproj` now carries the
engine's interface pack beside the binary, so the scene resolves its keys through the pack rather than naming
one; the guard scan did not list that line. The other notes are earlier tasks', already explained in their
entries; no test was removed, skipped or loosened here.

**Follow-ups noticed.**
- **A mod's kind cannot clip its own text.** The order slip draws its line under whatever clip the tree walk
  left, so text wider than the slip would hang out of it; the engine's field calls `UiDrawList.ClipTo` with
  its own box to cut it. Nothing in the mod's tests reaches it (its slips are wider than what is typed into
  them), and the fix is one call in the mod's own kind.
- **The typing scene never composes or pastes.** Its walk reports text and one key a frame, so the
  composition and clipboard paths are proven in the host's tests and not in a 2,000-widget frame. Worth a
  line in the walk if a later goal measures an input method committing a sentence.

## Orchestrator note (2026-12-23): final review, without waiting online
`origin/main` (cbbceaeb) is merged in. T10 stays open as goal.md allows: list it in the summary with its command and
budget. In the finish: run the local full gate and the adversary, write `summary.md`, push and stop. **Do not wait for
an online run**; the orchestrator opens the pull request, reads its result and merges. A real online failure comes back
as a task. The Mac runs only at night now (owner, 2026-12-23), so its absence is no gap in the summary.

## Adversary round 1 (2026-12-23): FIX FIRST

Reviewed at cbb6e209, branch `goal/m5-keyboard-text-entry`. The local full gate was green beside it:
`GREEN in 2,772.3s` (build 181.8s, tests (all) 2,568.5s, guard scan 21.9s). The adversary ran the fast check
in its own worktree (`GREEN in 146.6s`) and did not run `-Full`.

**Two blocking findings, both now tasks.**

- **T11, from finding 1 (bug).** `EditableText.Show` resets text, length, caret and anchor but leaves
  `_composingFrom` and `_composingLength` pointing at text that is gone. A view putting a value in a field
  while an input method is still composing then makes the next abandon - which happens on the next typed
  character, on any edit action, or on the next layout once the focus leaves - either throw out of
  `Array.Copy` or delete the wrong run. `NumberFieldWidget` shows through the same call, so a number field is
  hit too. Two probes against the public widget API were red: showing `"12"` mid-composition and then
  committing `日本` threw `ArgumentOutOfRangeException (length '-1')`; emptying the field mid-composition and
  then losing the focus threw the same with `-3`. This is the field-plus-view hand-off goal.md names under
  *Shared at the same time* crossed with *Done when* 5's composition cases, so it earns a task.
- **T12, from finding 2 (untested).** Nothing in the suite protects the caret coming back into view in a field
  whose text is wider than its box. Dropping `|| _laidOutCaret != Editable.Caret` from `TextFieldWidget.Stale`
  left all 957 `Economicon.UI.Tests` green, yet a player pressing Home or Left in a long field would see the
  text stay scrolled off. *Done when* 5's "text wider than the field" is proved only at the model level
  (`EditableTextScrollTests` calls `ScrollToShowTheCaret` directly) and never through the tree, so it earns a
  task with the probe as its acceptance.

**Notes, none of them blocking. Fixed here: one.** `CommittedPackTests`' doc comment was spliced mid-sentence
("... depends on idle as well (T6). A pack / The engine's own navigation pack ..."); the stray "A pack" is
removed in this session, a comment-only change needing no review.

**Follow-ups from the round, for the summary.**

- `TextFieldType.LayOut` returns 1 unconditionally, so the agent-visible `glyphRunsRebuilt` counts a rebuilt
  run on every frame the caret alone moved, when `TextFieldWidget.LayOut` rebuilt none. The number is
  reported, as *Performance* asks, but it over-counts for this one kind.
- The typing scene counts a character as taken whenever `WidgetTree.Type` answers a widget, even when the
  256-unit buffer refused it; once the field saturates, measured frames lay nothing out. Worth a reset or an
  assertion before T10's full-size run, which is held anyway.
- `UiDrawList.ClipTo` is internal (pre-existing from m5-widgets), so T9's follow-up "the fix is one call in the
  mod's own kind" is not in fact a call a mod can make today.
- `WidgetTree.Navigate` answers "taken" for a move inside an empty list or table, so that key is held back
  from the game although nothing moved.
- The windowed half of "the host starts and stops text input" is proved only by `HostSmoke.CheckTextInput`
  (CI's `RenderSmoke --host` exit code), not by a test; the offscreen half is tested.
- Scene allocation assertions ("other threads 0 bytes") are sensitive to a busy PC: m5-widgets'
  `DrawnTableLoadTests.RunTick_FrameAfterFrameOverSortsAndScrolls_AllocatesNothing` failed by 24 bytes while
  two GPU suites ran at once, and passed alone and on re-run. The new typing scene asserts the same thing.
- No real input method was exercised anywhere, as goal.md allows; a check by hand on the owner's PC is still
  owed.

**Guardrails clean.** The adversary read every line under "Notes for review" and found a reason in progress.md
for each (the two `UiFrameReportTests` renamed and extended in T2 with every assertion kept; the four declared
public API files from T1, T2, T6 and T9). No suppression, no skipped test, no loosened budget, no new package,
no process file touched.

**CI.** No online run exists for this branch and none can be started from here: since the owner's change of
2026-12-22 the check workflow runs on a pull request, on `main`, nightly or by hand, and `gh workflow run` is
outside the set an agent may use. CI therefore runs when the pull request opens, which is after T11 and T12.

## Orchestrator note (2026-12-23): main merged in; T11 and T12 are next
`origin/main` (d02e9376, data binding) is merged in. Do T11 and T12, both small, in one session if they fit. The second
review round is started by the orchestrator once they pass; T10 stays open as goal.md allows. **Do not wait for an online
run in a session.**

## 2026-12-23, T11: a view showing a value forgets the composition it replaces

`EditableText.Show` now forgets any composition before it replaces the text (`ForgetTheComposition`, new in
`EditableText.Composition.cs`, which `AbandonTheComposition` also uses for the two fields it cleared by hand).
Forgetting is right rather than abandoning: the run an abandon takes out sat in text the view has just
replaced, so taking it out would cut into the value the view put in. `NumberFieldWidget.ShowTheValue` shows
through the same call, so a number field is covered by the one change.

Four tests, all four red before the fix and green after (the red run threw
`ArgumentOutOfRangeException (length '-11')` out of `TakeOut`, which is the adversary's finding 1):

- `TextFieldKeyboardTests.Type_AfterAViewShowedAValueMidComposition_PutsTheCommittedTextOnTheEndOfIt`
- `TextFieldKeyboardTests.LayOut_AfterAViewEmptiedTheFieldMidCompositionAndTheFocusLeft_LeavesTheFieldEmpty`
- `NumberFieldWidgetTests.ShowTheWholeNumber_WhileAMethodIsComposing_LeavesTheCommitOnTheEndOfTheNumber`
- `EditableTextTests.Show_AValueWhileAMethodIsComposing_LeavesNoCompositionForTheNextAbandonToTakeOut`

Chose forgetting over abandoning-then-showing: routine, since abandoning first would take the composition out
of the text that is about to go anyway and would throw on an empty `Show`, and it is one line either way.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 131.5s` (build 26.2s, tests (fast) 99.9s,
guard scan 5.3s). No new "Notes for review" line: the six listed are earlier tasks', already explained.

**Looked at.** The two widget tests drive the real tree (`WidgetTree.Compose`, `.Type`, `.Focus`, `.LayOut`),
which is the path a host's keyboard takes, and the number-field one drives the registered
`engine:number-field` kind; the field's text was read back through the public `Editable.Text` after each.

## 2026-12-23, T12: the caret comes back into view through the tree and by its bound key

Two tests, no production change (the caret term in `TextFieldWidget.Stale` was already right; nothing proved
it):

- `TextFieldWidgetTests.LayOut_TheCaretMovedToTheStartOfTextWiderThanTheField_ScrollsItBackIntoView` lays a
  10-character-wide field out with 20 characters in it, moves the caret to the start and lays out again:
  `ScrollInPixels` is back to 0 and the caret stands inside the content box.
- `GameHostTests.NextFrame_TheKeyBoundToTheFirstCellInAFieldOfTextWiderThanIt_ShowsTheCaretBackAtItsStart`
  does the same in a running host by the key the engine's navigation pack binds to the first cell, and reads
  the caret back out of the frame's pixels (`CaretColumn` == `FieldInset`), so the player path is covered and
  not only the model call.

**The mutation the adversary named.** Dropping `|| _laidOutCaret != Editable.Caret` from
`TextFieldWidget.Stale` (with the field and its assignment removed too, or IDE0052 fails the build) now fails
both new tests: the tree test on its scroll offset and its caret rectangle, and the host test on "the field
scrolled back to the text's start". In the host test it is that scroll assertion that bites, not the pixel
one: `CaretColumn` still reads the caret at `FieldInset` with the field wrongly scrolled, so the pixels alone
would not catch this mutation (adversary round 2 note). `TextFieldWidget.cs` was restored with
`git checkout --` after each run.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 132.9s` (build 49.9s, tests (fast) 67.4s,
guard scan 15.7s). No new notes for review.

**Looked at.** The host test is the look: a real device draws the frame and the caret is found in the pixels
read back, at the field's inset, after the bound key arrived.

## Adversary round 2 (2026-12-23): SHIP

Reviewed at `3368a2af` (code head `b8ac4d9c`; the later commit is status.md only), branch
`goal/m5-keyboard-text-entry`. Round 2 confirmed round 1's two fixes only, as the workflow doc asks, and swept
nothing new. **No findings.** Both fixes hold, each guarded by a test that goes red when the fix is reverted,
and the acceptance items of T11 and T12 are met.

- **Finding 1 / T11 holds.** With only the `ForgetTheComposition();` line removed from `EditableText.Show`,
  all four new tests go red, reproducing both throw shapes round 1 saw
  (`ArgumentOutOfRangeException (length '-11')` and `('-14')`) and failing the number-field one on its text,
  which proves the shared path. `Show` is the only text-replacement path a view has
  (`NumberFieldWidget.ShowTheValue` and the CLI typing scene are the only callers), so the one change covers
  the number field; `Insert`'s `DeleteTheSelection` is a no-op after the reset, so the fix adds no new state,
  and `Show("")` now ends a composition cleanly instead of throwing.
- **Finding 2 / T12 holds.** With the caret term dropped from `TextFieldWidget.Stale` (and the unused field
  removed), the tree test fails on its scroll offset and its caret rectangle and the host test on its scroll
  assertion; both pass again after `git checkout --`.
- **Diff sweep since round 1 clean.** The two fix commits are additions only: no test removed, skipped or
  loosened, no suppression, no budget or baseline changed, no process file touched. The merge of `main` left
  every keyboard file alone.

**The adversary's fast check went red on a busy PC and is not a finding.** Running beside this session's
`-Full`, its worktree reported `RED in 575.3s` with two failures,
`GameHostTests.SampleSceneRecolour_HeldAtAnySpeed_MarksOneFrameAndRecoloursFromTheTargetTick(10)` and `(20)`
(`TimeoutException` out of `SimulationDriver.CheckFault`, the check itself noting other programs used 54% of
the PC). Both pass when re-run alone, and neither file is touched by this goal - they came in with the
data-binding merge from `main`.

**Notes from round 2, none blocking. Fixed here: one.** The T12 entry above said the host test fails "in its
pixels" under the mutation; it fails on the scroll assertion, and the wording is corrected in this session (a
progress-note change needing no review).

**Follow-ups added by round 2, for the summary.**

- A caret quad drawn left of the field's content box is clamped to the box edge rather than clipped away: in
  the mutated build `CaretColumn` read the caret at the field inset while it stood 10 pixels outside the box.
  Not reachable with the caret term in place, since layout runs whenever the caret moved, but it makes
  pixel-level caret assertions in `GameHostTests.TypingResponses` weaker evidence than they look.
- The fast check is load-sensitive beyond allocation assertions: the simulation driver can time out on a busy
  PC (above). Merged code, not this goal's, but worth the owner knowing the gate can go red for a reason that
  is not the code.

## Finish (2026-12-23): the gates, before and after

- **The full gate at this head** (code head `b8ac4d9c`; the commits after it are notes and status only):
  `pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 1,572.4s** (build 151.3s, tests (all) 1,405.0s,
  guard scan 15.7s), five notes for review and no failure.
- **The same gate at the merge base** `d02e9376`, measured in a throwaway detached worktree beside this one
  (now removed) so *Done when* 8's "before and after" is a real pair on this PC rather than a figure from
  another goal: **GREEN in 1,224.8s** (build 135.0s, tests (all) 1,080.8s, guard scan 9.0s). The goal adds
  347.6s, nearly all of it tests (+324.2s), for the roughly 390 test cases it adds, among them the drawn-host
  and allocation ones. Neither run shared the PC with anything of the owner's.
- **`tradegame-game` unchanged**, pointed at this worktree with `EngineRoot`: `scripts/check.ps1 -Full`
  **GREEN in 103.0s** (build 43.5s, tests (all) 54.5s, guard scan 4.9s), exit 0, with `git status --porcelain`
  empty there before and after.
- **No online run yet**, for the reason round 1 recorded: the check workflow runs on a pull request, on `main`,
  nightly or by hand, and `gh workflow run` is outside the set an agent may use. CI runs when the pull request
  opens.

## 2026-12-25 - T10: measured on the quiet PC, done

Taken 2026-12-25, 03:15 to 03:32, on the owner's PC (Ryzen 9 9950X3D, Direct3D 12) in Release at `86876e76`, on processors 16 to 31,
with the owner away for 13 hours, every agent paused and the processor 0 to 1% busy before the first pass.

`presentation:typing-load`, 2,000 widgets at 2560x1440: median 0.96, 0.96, 0.96 ms, 99th percentile 1.00, 1.00, 1.01 ms, maximum
1.50, 1.56, 1.59 ms, 0 bytes a frame. The character and the focus move land in the first frame begun after the event: the scene
faults on any frame where they do not, and none did. First baseline recorded over five quiet runs (`benchmarks/baselines.jsonl`: one new line a scenario, nothing stored before was changed), and the pass after it exited 0.
