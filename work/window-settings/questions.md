# Questions for the owner

Nothing is waiting on you. The entries below are choices agents made and carried on with, for you to read at
the end; reverse any of them and the work is redone.

## A1 (T1, 2026-12-24): Owner review: player settings live beside the window, not in a project of their own
**Question:** Which assembly holds the settings registry, the player's folder and the settings file?
**Options:**
- `Economicon.Platform`, with the window and the input bindings. The projects that need settings all see it
  already (`Economicon.Render` → `Economicon.Platform`, and `Economicon.UI` and `Economicon.Host` through it),
  the player's folder is a platform question goal.md already puts there, and the registry is headless: its
  tests go in `tests/Economicon.Platform.Tests`, which runs without a display, while window work goes in
  `tests/Economicon.Platform.WindowAndInput.Tests`.
- A new `Economicon.Settings` project. It would keep settings off SDL, but every consumer would gain a
  reference, and it costs a line in `Economicon.slnx`, in all four `.github/*.slnf` files, a test project and
  a declared public API file before a single setting exists. No second consumer needs the separation: nothing
  in `src/` that wants settings is upstream of `Economicon.Platform`.
- `Economicon.Core`. Rejected: `Economicon.Core` is referenced by the simulation assemblies, and goal.md's
  *Never in the simulation* wants the opposite - a settings type the sim cannot reach (T6 proves it with a
  reference test, which is only meaningful if settings sit downstream of the sim).
**Chosen:** `Economicon.Platform`. It is where goal.md already puts the player's folder, it is downstream of
every simulation assembly, and it needs no new project, solution entry or filter line.
**To change it later:** moving the types to a new project and repointing the references; the public API is
`Economicon.Platform`'s either way, so a game or mod written against it would have to change its `using` lines.

## A2 (T2, 2026-12-24): A change is written when the game hands it over, not the moment it is set
**Question:** What gathers several settings changed together into one write of the file?
**Options:**
- The run hands them over: a set marks the registry changed and costs nothing, and the owner of the loop
  calls one method that gives every change since the last call to the write thread as one whole file. Every
  set made between two of those calls is written once, whatever order or speed the disk runs at, so the
  "written once" guarantee is a fact of the design rather than a race a test has to catch.
- A wait after each set (a debounce): the set itself starts the clock and the write happens some
  milliseconds later, gathering whatever else arrives meanwhile. It needs nobody to call anything, but how
  many writes a burst of sets costs then depends on timing, which no test on this PC can pin down (the owner
  games while agents work), and a run that ends inside the wait loses the change.
- A write per set: simplest, but a player dragging a slider would write the file on every step.
**Chosen:** the run hands them over (`SaveAnyChange`). The host calls it once a frame, which is what T4
builds, and the command line calls it before it exits. Nothing touches a file on the thread that set the
setting either way: the bytes go to a thread of the file's own.
**To change it later:** the debounce would be a timer inside the settings file and the host would stop
calling it; the public method would go. Nothing outside the engine depends on it yet.

## A3 (T2, 2026-12-24): A file that could not be read whole is copied aside, not moved
**Question:** How is a damaged settings file kept, so the next save does not take the player's choices with it?
**Options:**
- Copied to `settings.json.unreadable` beside the live file, which is left where it is. The run goes on
  reading nothing more from it, the next save replaces the live file, and the copy stays for the player or an
  agent to look at.
- Renamed aside, leaving no live file until the next save. It keeps one file instead of two, but a run that
  reads a file with one bad value and then never saves would have thrown away a file whose other settings it
  did read.
**Chosen:** copied. Keeping the live file costs one copy of a file of a few hundred bytes, once, at start.
**To change it later:** one call; no format or API changes.

## A4 (T3, 2026-12-24): Owner review: a display is remembered by its name and where it sits
**Question:** What identity does a saved choice of display carry, so the next start finds the same screen?
**Options:**
- The display's name and the corner of the desktop area it covers (`"Optix MAG27C at 2560,153"`). It survives
  a restart and a change of resolution, and it tells two identical monitors apart - the owner's PC has two
  called "Optix MAG27C", which a name alone could not separate (read from a run of
  `App.ListDisplays` on it). A player who rearranges his monitors loses the match and gets the first display,
  which is the fallback the goal already asks for.
- The system's own number for a display. Rejected on the documentation: SDL calls it "a unique ID for a
  display for the time it is connected to the system" and says "if the display is disconnected and
  reconnected, it will get a new ID" (wiki.libsdl.org/SDL3/SDL_DisplayID), so nothing saved can be matched
  by it at all.
- The name alone. It is steady through any rearranging, but SDL promises nothing about it being unique, and
  two monitors of one model answer to it on the owner's own PC.
- The display's place in the list, as a number. Steady only while the layout is: plugging a monitor in
  renumbers them, so the window would move to a screen the player never chose.
**Chosen:** name and corner. It is the only one of the four that both survives a restart and separates two
identical monitors, which is the layout the owner has.
**To change it later:** the identity is one line in `Display`; a saved file written with the old form stops
matching, so every player's chosen display falls back to the first one once.

## A5 (T3, 2026-12-24): Owner review: a game window can be resized by dragging its edge
**Question:** May a window be resized by hand, which it could not be before?
**Options:**
- Yes. SDL refuses to maximize a window that may not be resized, so maximized needs it; and a game window
  whose edge cannot be dragged is unusual.
- No, and give up maximized. The goal lists it as one of the three modes.
- No, and turn resizing on only while the window is maximized. The window manager would then refuse a
  player's own drag of the edge a moment after honouring the maximize button, which reads as a bug.
**Chosen:** yes, for every window the engine opens. Drawing already follows a resize (the window's size in
pixels and its display scale are read per frame and the swapchain follows), so nothing else had to change.
**To change it later:** one property at creation, and maximized would have to go or be worked out by hand.

## A6 (T3, 2026-12-24): A mode the system will not give is still the mode the window reports, with a warning
**Question:** What does a window report when the system refuses to maximize it?
**Options:**
- The mode it was asked for, with a warning in the log saying the system refused and why. The engine and the
  player's settings agree on one answer, and nothing is hidden: a build server, which has no window manager
  at all, logs the refusal every time.
- Fall back to filling what the display leaves free, by hand. It makes the window look maximized anywhere,
  but the system then disagrees with its own maximize button, and the fallback is a path no test on any
  machine the engine builds on could prove right.
- Throw. A refusal is not a fault in the game: no system this is known to happen on is one a player plays on.
**Chosen:** the mode it was asked for, with the warning. Fullscreen is read back from the system itself,
which answers for it on every video driver, so only maximized rests on what was asked.
**To change it later:** one method; the log line would go with it.

## A7 (T4, 2026-12-24): A setting is changed and read on the thread that draws the frames
**Question:** Which thread may change a player setting, and when does the change reach the window?
**Options:**
- The thread that draws the frames, with the host looking for a change at the top of every frame. A window
  may only be changed from the thread that made it, which is that one, so no handover is needed; the picture
  that frame draws is already of the window's new size; and the look for a change is two number comparisons,
  which a frame can afford. The registry needs no lock, which answers T1's open question about two threads.
- The registry announces a change to whoever subscribed. A mod could react without being asked each frame,
  but a set would then run whatever the subscriber does on whichever thread set it, which is exactly what a
  window must not have, and nothing in the engine wants it yet.
- A set may come from any thread and the host applies it on the next frame. It would need a lock or a queue
  around every value, for one caller the engine does not have.
**Chosen:** the frame thread. The host's own rule already holds for everything else it owns: a view opens, a
binding loads and a speed is queued between frames, on the thread that made the host.
**To change it later:** the registry would need a guard around its values and a queue the frame drains; the
settings a frame reads would stay as they are.

## A8 (T4, 2026-12-24): The host saves a change every frame, and a disk that refuses one is logged
**Question:** Who decides when a changed setting is written, now that the host knows about the file?
**Options:**
- The host hands any change over at the top of every frame. A player's change is on disk within a frame of
  him making it, nothing is written when nothing changed, and a game that wants to decide for itself keeps
  the file and gives the host none.
- The game calls for a save itself. Nothing is written the game did not ask for, but every game has to
  remember to, and a change made in a settings screen would sit unsaved until it did.
**Chosen:** the host hands it over every frame. Writing is already off the frame thread and a save with
nothing to write touches no file, so the frame pays two comparisons for it. A disk that refuses a save is
logged as a warning and the next change is written again, rather than taking the frame down.
**To change it later:** one call at the top of the frame, and the game would call for its own saves.
