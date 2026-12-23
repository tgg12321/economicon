# Questions for the owner

Nothing is parked: no task waits on an answer, and planning found no creative or guardrail choice. goal.md
already names the recommendation for every trade-off it foresaw and says to take it, so each is a task's to
log rather than to ask.

The four recommendations goal.md directs are logged as `Owner review:` assumptions by the task that takes
them: modifiers on a binding and the name for the usual shortcut key (T3), the default keys shipping as a
data pack with its own ID (T3), what the interface claims of the keyboard while a field has focus (T6), and
edits replaying the frame's ordered event buffer rather than the key sets, keeping the oldest on overflow
(T1).

The choices goal.md leaves to agents (focus storage, the navigation action IDs, which default keys, whether
arrows wrap, how Tab enters and leaves a list or table, the caret's look and blink, word boundaries, where the
composition window is placed, how a refused number is marked, the names of the modifiers, where the default
pack's folder sits) are recorded in progress.md by the task that makes each one.

Assumptions the owner can reverse are listed below as they are taken, each under an `A<n>` heading.

## A1 (T1, 2026-12-23): Owner review: edits replay the frame's ordered list of keys and text
**Question:** Should a text field replay the frame's ordered buffer of text, composition and keys, keeping the
oldest and dropping the rest when a frame carries more than the buffer holds, rather than reading the frame's
sets of keys held, pressed and released?
**Options:** goal.md (*Approach*, "Order of events") names this and says to take it. The sets cannot tell
typing a, pressing Left and typing b from typing a and b with a Left somewhere in the frame: the first leaves
ba and the second ab, and the sets read the same both ways. The cost is a second thing a frame's input
carries, 64 events and 2,048 chars of it, about 3 KB allocated once with the pump and nothing per frame. The
ordered buffer therefore also holds plain key presses, not only text, composition and repeats, because
goal.md's own read-back example puts a Left between two typed characters.
**Chosen:** The buffer, as goal.md directs. A frame that carries more than it holds keeps the oldest, counts
the rest in a number the state reports, and says so once in the log; the frame's JSON reports how many the
keyboard did and how many were dropped, and never the text itself.
**To change it later:** The buffer and the four kinds of event are read by the text field, the number field
and the interface's keyboard step, all built on top of it in this goal. Going back to the key sets would mean
rewriting what each of those replays, and giving up the case above.

## A2 (T1, 2026-12-23): Owner review: injected text lives in an arena the app owns, not in SDL
**Question:** Who owns the memory of a text event that a test or a tool injects, given that an SDL text event
carries a pointer rather than the text?
**Options:** SDL frees only the pointers it allocated for itself, and the two calls it does that with are not
in the bindings this engine uses, so pushing text through SDL's own copying path is not available. Three ways
were weighed: a slot in an arena the app owns that comes back when the pump has copied the text out (exact,
and a bound the engine can report); a ring with no return (about 25 lines less, but the 33rd text injected
before a frame silently writes over the first and nothing can detect it); and one allocation per injection
freed when the injection is thrown away (exact and simplest, but a tool that injects a million characters
holds every one of them).
**Chosen:** The arena, 32 slots of 512 bytes, pinned so nothing has to be freed by hand and made only on the
first injection. A slot comes back the moment the pump has copied the text, including when the pump then
drops it because the window is not taking text. Injecting a 33rd text before a frame runs says so rather than
writing over text an event still points at.
**To change it later:** It is behind the injection calls and the pump; nothing outside the platform sees it.
Changing the number or size of the slots is a constant, and dropping the arena for one of the other two ways
would be about a day.
