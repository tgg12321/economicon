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

## A3 (T3, 2026-12-23): Owner review: a binding lists its modifiers by name, and the longest match wins the key
**Question:** What shape does the modifier field take on a binding, and what happens when two bindings on one
key both match?
**Options:** Three shapes were weighed. A list of names (`"modifiers": ["shift"]`) reads the way the two
fields beside it already read, leaves the field out entirely when a binding wants none, and lets a mod patch
the one field without touching the rest of the def. Four true-or-false fields would have put four lines in
every def that wants none of them and made "the usual shortcut key" impossible to express at all. One packed
number would have been unreadable in a file a player edits by hand. For two bindings matching on one key:
the one naming the most modifiers that are held is the only one that acts, which is what every desktop does
and what Shift+Tab needs; letting both act would have moved the focus two ways at once.
**Chosen:** One optional list of names. A binding with no list acts whatever else is held, exactly as every
binding did before the field existed, so every binding file already committed loads and behaves as before.
Left and right keys of a pair count the same, as SDL's own folded masks do. The order a frame walks the
bindings in is worked out once when the content loads, so resolving a frame still allocates nothing.
**To change it later:** The field is read in one method of the loader and the walk is one method of the
resolve. Changing the shape would rewrite every binding file that names a modifier, which today is the
engine's navigation pack and one test mod.

## A4 (T3, 2026-12-23): Owner review: the modifiers are named shift, control, alt, gui and shortcut
**Question:** What are the five modifier names a binding def writes, and which one stands for the key a
machine's own shortcuts use?
**Options:** Prior art was read for both. SDL3 names its folded masks `SDL_KMOD_SHIFT`, `SDL_KMOD_CTRL`,
`SDL_KMOD_ALT` and `SDL_KMOD_GUI`, and has no cross-platform name at all. GTK 4 parses `<Shift>`, `<Ctrl>`,
`<Alt>`, `<Meta>`, `<Super>` and `<Hyper>`, and resolves a `<Primary>` token through a platform call. Electron
spells the cross-platform one `CommandOrControl`, short `CmdOrCtrl`, and documents it as Command on macOS and
Control on Windows and Linux. For the fourth key, `gui` follows the engine's own key names (`Key.LeftGui`),
where `command` would be wrong on Windows and `super` wrong on macOS. For the fifth, `shortcut` was taken over
`primary` (which this engine already uses for a mouse button) and over `command-or-control` (longer, and it
names two keys for one idea).
**Chosen:** `shift`, `control`, `alt`, `gui` and `shortcut`, in lower case as the `device` field's names are,
because both are a closed engine set rather than a name read off an input enum. `shortcut` resolves to the
Command key on macOS and the Control key elsewhere.
**To change it later:** Each name appears once in one table in the platform, and in the binding files that
name it. Renaming one would be a find-and-replace plus a line in each affected pack.

## A5 (T3, 2026-12-23): Owner review: the navigation keys are the ones every desktop already uses
**Question:** Which keys should the default navigation pack bind, and to which actions?
**Options:** The W3C's ARIA Authoring Practices were read for the list, the tab strip and the grid, because
they are the written-down form of what every desktop settled on. They give: arrows to move inside a widget,
Home and End to reach its ends, the page keys to move by a screenful in a grid, Space or Enter to act, Escape
to leave, and Tab to move between widgets rather than inside one, with a list or a grid counting as a single
stop. Inventing a scheme of our own was not weighed seriously: a player who has to learn new navigation keys
for this game alone is the cost, and there is no gain.
**Chosen:** Tab and Shift+Tab move between widgets; the four arrows move inside one; Home and End reach its
first and last; the two page keys move by a screenful; Enter, the keypad's Enter and Space act; Escape leaves.
Twelve actions over fourteen bindings, every one of them in the pack and none in engine code.
**To change it later:** It is one def file. A game or a player changes any of it with a patch, and nothing in
the engine has to be rebuilt.

## A6 (T4, 2026-12-23): Owner review: the twelve navigation moves are the engine's own, and only their keys are data
**Question:** How does a navigation action a pack bound reach the interface, which cannot read the keyboard
at all, and can a mod add a navigation move of its own as well as a key?
**Options:**
- *A closed list of the twelve moves in the interface, with the pack's action IDs beside it* (chosen). A host
  resolves the frame's bindings as it does any other action and looks each ID up in that list; the interface
  never sees a key. A mod moves any of the twelve onto any key, and a widget kind a mod registers answers the
  same twelve the engine's kinds do. A thirteenth kind of move needs an engine change.
- *Hand the interface the action IDs themselves and let each widget compare them.* A mod could then invent an
  action ID, but no widget would understand it, so nothing is gained; every widget would compare text instead
  of a number on the frame path, and there would be no one place that says which actions are navigation.
- *Let the interface read the input state directly.* Refused by the dependency rule: presentation sits above
  the platform and holds no reference to it, so this would mean a new reference for every game.
**Chosen:** The closed list. It is the same shape the keyboard's own keys and the five modifier names already
have: a closed engine set, with the content - which key does what - entirely in the pack. The interface also
stays testable without a window, because a test calls the move directly.
**To change it later:** The list is one enum and one table of IDs beside it. Adding a move is a line in each
plus whatever answers it; letting a mod add one would mean widgets comparing IDs, which is the option above.

## A7 (T5, 2026-12-23): Pasting two lines into a field keeps both lots of text, joined into one
**Question:** A field shows one line. When text with line breaks in it is pasted, is the text after the first
break kept and joined on, or dropped?
**Options:** Strip the breaks and keep the text around them, which is the value sanitization the HTML
specification gives a one-line text input ("strip newlines from the value") and what browsers do; or stop at
the first break, which older Windows edit controls did and which silently loses whatever followed it.
**Chosen:** Strip the breaks and keep the text. Someone pasting a two-line address into a one-line field is
far more likely to want to fix the joined-up result than to find half of it gone with nothing said. Nothing is
lost without a reason: the only text a paste refuses is what passes the field's length, and the field reports
how much that was.
**To change it later:** One branch in the insert loop, with its two tests. The field's length limit and the
count of what it refused are unaffected either way.

## A8 (T5, 2026-12-23): A word step treats letters, punctuation and spaces as three different things
**Question:** What is one word, for the step the control key makes with the left and right arrows?
**Options:** Three kinds - a run of letters and digits, a run of anything else that is not a space, and spaces
between them - which is what Windows' own fields and every code editor do, so `one.two` is three words; or two
kinds, anything against spaces, which makes `one.two` one word and means a step crosses a whole
`good.price.base` at once.
**Chosen:** Three kinds. It is what a person moving through a name or an identifier expects, and both rules
cost the same. Combining marks and characters above the basic plane never decide a kind, because a word step
walks whole characters and asks only the first code point of each.
**To change it later:** One method of three lines and the cases in two test tables.

## A9 (T6, 2026-12-23): Owner review: the interface says which keys it took, and a held key stays with the game
**Question:** How does the interface tell the game's bindings that the keyboard is its own over a frame?
**Options:** One flag, as the pointer has, which can only mean the whole keyboard at once and cannot hold back
the one key navigation just used while leaving the rest to the game; or the set of keys the interface took
this frame, which a field fills with every key and a list fills with the arrow it answered. The set is
32 bytes, built once by whoever fills it and cleared each frame, so a frame still allocates nothing.
**Chosen:** The set of keys. It is the only shape that answers all three cases the goal asks for (every key
while a field is typed in, the navigation keys alone while another widget holds the focus, nothing while the
game has the keyboard), and the rule that a key held since before the claim stays with the game until it is
released lives in one place beside it, so a game that writes its own input step cannot forget it.
**To change it later:** The member on the value the interface answers with is public API, so a game that fills
it would have to change with it; the rule that keeps a held key with the game is one block of the frame's
resolve and two sets.

## A10 (T6, 2026-12-23): Owner review: a widget kind that follows a press is offered every frame of it
**Question:** How does a kind that drags something out - a field dragging a selection - see the whole press?
**Options:** A new member on the widget kind offered the frame while this widget holds the press, from the
frame it began in to the frame it comes up in; or the finished click alone, which every other kind uses and
which cannot tell a drag from a click at all.
**Chosen:** The new member. Dragging a selection with the pointer is in the goal, and a kind a mod registers
gets it through the same member the engine's field does. The click a kind already answers is untouched.
**To change it later:** One member of the public widget kind, which a mod's kind may already be using.

## A11 (T7, 2026-12-23): Owner review: typing works in a host with no window, so an agent can type headlessly
**Question:** The system sends text only to a window that asked for it, and an offscreen host has no window
at all. Does injected text reach such a host, or is typing untestable and undrivable without a window?
**Options:**
- *Text injected with no window named reaches the frame* (chosen). The pump keeps a text event that names no
  window and gates one that names a window on that window having asked for text, exactly as before. Only an
  injection into a windowless host can make the first kind, because every injection made for a window sets
  its ID.
- *Leave the gate as it was and prove typing with a real window.* The next-frame proof would then need a
  window and a swapchain inside the test tier, which cannot be done on macOS, where a GPU device exists only
  on the process main thread; the gate's tests do not own it.
- *Give a windowless host a text-input flag of its own in the platform,* so the gate reads that instead. It
  emulates a system that is not there: nothing can send text to a host with no window but injection.
**Chosen:** The first. The visibility rule asks that whatever a person can do, an agent can do with no window
(design principle 7), and typing is the first thing in this goal a window would otherwise have been needed
for. The windowed half is still proven, by the host smoke program, which CI runs with a hidden window on all
three systems.
**To change it later:** One condition in the pump and the windowless injection's constructor, which now takes
the application rather than nothing. Every test that types into a host would go back to needing a window.

## A12 (T7, 2026-12-23): Owner review: editing a field is a second closed set of actions beside the moves
**Question:** The twelve navigation moves have no name for selecting with the arrows, stepping over a word,
deleting, or the clipboard. How do those keys reach a field, given that the interface reads no key?
**Options:**
- *A second closed set, the fourteen editing actions, read exactly as the navigation ones are* (chosen). The
  host looks a resolved action up in both tables and tells the screen whichever came back; the plain arrows,
  Home and End stay navigation moves, because one step left inside a field is one character left.
- *Add the fourteen to the navigation set,* making twenty-six moves. One table and one call, but "navigation"
  would then name deleting and the clipboard, and every widget kind would answer a switch over all of them.
- *Let the field read the frame's keys itself.* Refused by A6 and by the dependency rule: the interface holds
  no reference to the platform's input, and the keys would stop being pack data.
**Chosen:** The second set. It is the same shape A6 settled for navigation, so a widget kind a mod registers
answers editing the way the engine's field does, and every editing key is in the pack a player patches. The
split also keeps each set readable: twelve moves about a screen, fourteen edits inside text.
**To change it later:** One enum, one table of IDs, one member on the public widget kind and fourteen lines of
the pack. A mod's kind may already be answering the member.

## A13 (T7, 2026-12-23): Owner review: a composition is held in the field's own text and taken out if abandoned
**Question:** While an input method is composing, where does what it is composing live: in the field's text,
or in a buffer of its own drawn beside it?
**Options:**
- *In the field's own text, with the field remembering which run of it is the composition* (chosen). The
  existing layout, scroll, caret and drawing paths show it with no second path at all, and ending a
  composition is taking that run back out. While it lasts, a game's view that reads the field's value sees
  what is being composed, so a view that wants committed text alone waits for the field to stop composing.
- *A second buffer, laid out and drawn beside the text.* The value a view reads would never hold a half-formed
  word, but the layout, the scroll, the caret and the selection would each need a second path through the
  composition, and the field would carry a second buffer of its own.
**Chosen:** The first. It is what SDL's own reference input-method demo does with the two events (its
composition is one string it overwrites on each editing event and clears when text is committed), and the
field already had one buffer, one layout and one caret for every other kind of edit. A view is given
something to read the state by, so the half-formed word is visible rather than hidden.
**To change it later:** Two fields on the editing model and the one method that puts a composition in; the
field's own layout and drawing would not change, because they read the text either way.

## A14 (T7, 2026-12-23): The editing keys are the ones Windows' fields use, with whole words on Control
**Question:** Which keys do the fourteen editing actions ship on?
**Options:** Shift with an arrow, Home or End to select; Control with an arrow for a whole word; Backspace and
Delete; and the machine's own shortcut key with A, C, X and V for select all, copy, cut and paste. The
alternative for the word steps was the shortcut key as well, which is Command on macOS, where a word step is
actually Option and an arrow and Command and an arrow is the start of the line.
**Chosen:** Control for the word steps, and the shortcut key for select all and the clipboard. The clipboard
shortcuts really are the machine's own on every system; a word step is Control and an arrow on the systems
this engine is built for, and nothing in the engine stops a pack moving it.
**To change it later:** Two lines of the pack per key, which is what a player's or a mod's own pack does.

## A15 (T8, 2026-12-23): A number field reads and writes numbers exactly as the game's own files do
**Question:** What plain form does a number field read and write for a whole number and for a fixed-point step?
**Options:** The engine's own number grammar, the one every content file is written in and the exact inverse
of how a fixed-point value prints, which reads every digit over whole numbers and names the reason when it
refuses; or the platform's own invariant parsing, which also ignores the system language but accepts forms
the engine's files do not, gives no reason, and rounds a fixed-point value differently.
**Chosen:** the engine's own grammar. A number copied between a field and a file means the same thing either
way, the same text is the same value on every machine, and the refusals the field shows come from the same
reader a modder is told off by. A whole number shows as its digits, a step as the shortest decimal that reads
back as the same value: 1.5, 2, 0, -1234.5.
**To change it later:** one method of the range, and the tests that pin the texts it writes.

## A16 (T8, 2026-12-23): A refused number is marked by the field's own face
**Question:** How is a number field holding something its range refuses marked?
**Options:** The field's face, in a colour of the look; a bar along its bottom edge, as the caret and the
focus mark are drawn; or the text itself in another colour.
**Chosen:** the face. It is the one mark that shows on an empty field, on the field holding the keyboard
(where the focus mark already covers the edges), and in a picture with no colour to speak of, and it costs
nothing on the frame path. What the refusal is - not a number, past what the type holds, under the lowest,
over the highest - is readable from the field's state whatever the look does.
**To change it later:** one method of the kind that draws every field, and the three tests that read the face
out of the draw list and out of the picture's pixels.

## A17 (T9, 2026-12-23): Owner review: a mod can see when the text it is drawing has moved
**Question:** How does a widget kind a mod registered know that a layout of its text is stale, which the
engine's own field knows from a counter the engine kept to itself?
**Options:** Open that counter (how many times the text has moved) to anyone holding the text, which is one
line of the declared interface and exactly what the engine's field reads; or leave it closed and have a mod's
kind lay its text out again every frame, which costs a layout a frame on every such widget and is work a game
built on a mod's widgets would pay for ever; or have a mod keep its own copy of the text to compare against,
which doubles the memory and is wrong the moment the text is longer than the copy.
**Chosen:** open it. A widget kind a mod registers is meant to be able to do whatever the engine's own kinds
do (design principle 3), and skipping the layout when nothing has moved is the whole of how the engine's field
stays free of work on a frame that only moved the caret. The mod's order slip now reads it exactly as the
engine's field does, and nothing else about the text model changed.
**To change it later:** the member goes back to being the engine's own, and the mod's kind lays its text out
every frame instead - no engine behaviour depends on it.
