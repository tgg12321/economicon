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

## A9 (T5, 2026-12-24): A player's rebinding is one key per action, over every key the packs bound
**Question:** What exactly does a player's rebinding replace, and what shape is it saved in?
**Options:**
- One key per action, laid over every key binding the packs declared for it, saved as the action's ID and
  the key's name. What a player does in an options screen is "press the key you want for this", which gives
  one key; a mouse button, a wheel turn or a gamepad button a pack bound to the same action still acts,
  because none of those is what the player just pressed. The saved form reads and writes as plain text, so
  a file written by one build is readable by the next whatever the key numbers do.
- A whole list of bindings per action, replacing everything the packs declared. A player could bind two keys
  to one action, but the screen that collects them does not exist and nothing in the goal asks for one.
- The key with its modifiers, so Shift and X could be rebound. The resolver already reads modifiers, but a
  player pressing one key is the case the goal names, and the saved form can grow a modifier field later
  without the files written before it becoming unreadable.
**Chosen:** one bare key per action. It is what an options screen collects, it is the smallest thing that
meets the goal, and both of the others are additions to it rather than changes to what it does.
**To change it later:** the file would grow a field beside the key's name and the table would carry the
modifiers through; a file written today would still read, with no modifiers held.

## A10 (T5, 2026-12-24): Owner review: the language takes effect at the next start, and says so
**Question:** Does changing the language take effect at once or at the next start?
**Options:**
- At the next start. Every wording the game holds was built in the language that was in use when the content
  loaded, so putting a new one into force means building them again. The engine says so when the setting is
  set, and a screen can tell the player that the new language comes with the next start. Nothing in the
  engine has to be built for it, and nothing is claimed that does not happen.
- At once, with the host rebuilding the wording when the setting changes. The engine can already switch the
  look and the wording over several frames, so a game can drive it; making the host do it from the setting
  would mean the host owning that switch, deciding when it may interrupt, and what a frame draws while it
  runs - none of which this goal asks for.
**Chosen:** at the next start. It is what the goal asks for ("the chosen language is saved and is in force
at the next start"), it is honest about what happens, and it is the half of the pair that proves a setting
can say it waits for a restart.
**To change it later:** the host would drive the switch from the setting and the setting's declaration would
say it takes effect at once; nothing saved would change.

## A11 (T5, 2026-12-24): A value for a setting nothing has declared yet is kept and written back
**Question:** What becomes of a value in the file for a setting this run has not declared when it is read?
**Options:**
- Kept as it stands, written back out on every save, and put into the setting the moment something declares
  it. A mod that is not loaded keeps the player's choice, and the engine's own language setting, which
  cannot be declared before the packs are loaded, gets the value the last run left. One call says "read what
  is now declared", which a game makes once its content has loaded.
- Dropped, as it was before this task. Simple, but the next save takes the missing mod's choices with it and
  the language could never be saved at all, both of which the goal names.
- The whole file read again after the content loads. The file would be read twice and a value the player
  changed in between would be overwritten by the one on disk.
**Chosen:** kept and written back. It is what the goal's "a missing mod's settings are kept" asks for, and
the language setting needs the same mechanism, so there is one of them and not two.
**To change it later:** the kept values would be dropped at the read and the call would go; every setting
declared after the read would then stand at its default.

## A12 (T6, 2026-12-24): A listing of the settings comes back sorted by ID, not in declaration order
**Question:** In what order does a listing of every declared setting come back?
**Options:** Declaration order is the order a screen would show them in and costs nothing to produce, but it
is the order the packs happened to load in, so one run's listing need not match another's and a mod loaded
earlier moves everything after it. Sorted by ID is one order on every machine and in every run, whatever
mods are loaded, which is what makes two listings comparable; it costs a sort of a list that holds one entry
per setting and is read by a player, an agent or a screen, never by a frame.
**Chosen:** sorted by ID. An agent reads the listing to check its own work and compares two runs by it
(visibility rule), and a screen that wants its own order has each setting's declaration in the listing to
order by. The sort is `NamespacedId`'s own order, the one the engine already breaks ties between systems by.
**To change it later:** `PlayerSettings.List` would drop its sort; nothing else reads the order.

## A13 (T6, 2026-12-24): A reset puts one setting back and writes the default into the file
**Question:** What does a reset do to the saved file: write the default out, or drop the setting from it?
**Options:** Writing the default out keeps the file one shape - every declared setting has a line - so a
reader never has to tell "absent" from "at its default", and a reset is in force at the next start because
the file says so. Dropping the line would make the file smaller and would let a later change of a default
reach a player who had reset, but it needs the writer to know which values are defaults and the reader to
treat an absent line and a default line alike, and it would silently change what a player chose when a
default moves.
**Chosen:** write the default out. The file already writes every declared setting, and a default that moves
between builds should not quietly change what a player sees without them asking for it.
**To change it later:** the writer would skip a value equal to its default, and the reset would have to mark
the file changed even where the value did not move, so that the line really goes.

## A14 (T7, 2026-12-24): Owner review: a tool with no screen offers every setting but the choice of display
**Question:** Which settings can `econ settings` and a served run offer, when neither has a window?
**Options:** All three of the engine's own, with a stand-in display list, would let the command line change
the screen too - but the stand-in is not the player's real monitor, so a saved choice of display becomes a
value the registry cannot take: it falls back to the stand-in, the file is kept aside as unreadable, and the
next save writes the fallback out. One `econ settings set --id economicon:interface-scale` would then cost
the player the monitor he picked. Declaring only the settings a window is not needed for leaves the display
line undeclared, and an undeclared value is kept exactly as it stands and written back untouched
(A11), at the cost that the display cannot be read or changed from `econ`.
**Chosen:** declare only the window mode and the interface scale, through the new public
`EngineSettings.DeclareWhereThereIsNoScreen`, which the real constructor now calls too so the two paths
cannot drift. `econ settings` and a served run both use it; `econ settings --folder <a real player folder>`
is therefore safe to run against a game's own settings. A test writes a display line by hand, sets the scale
over it, and asserts the display line is still there and that nothing was kept aside. Displays are the one
thing a screenless process genuinely cannot know, so refusing to guess is the honest answer rather than a
gap: the host and the example screen (T8) are where a player picks a monitor.
**To change it later:** `SettingsCommand` and `ServedWorld.Settings` would build their registry from a
display list instead, and something would have to say where that list comes from.

## A15 (T7, 2026-12-24): A served run's settings last as long as the run and reach no file
**Question:** Does a change made through the control API reach a player's settings file?
**Options:** Writing a file would make a change survive the serve, but `econ serve` runs a scenario, not a
player: the only folder it has is its run folder, and writing a `settings.json` into it would claim to be a
player's own folder when it is not. Keeping the change in the run means an agent can list, read, change and
reset over a live run, and nothing it does there touches anything on disk.
**Chosen:** no file over a serve. The answer says so - its `folder` is null - and the method's own
description points at `econ settings` as the one that reads and writes a player's file. The two cover the
goal item between them: the command line for the file, the control API for a run.
**To change it later:** a serve would take a player folder on its command line and open a `SettingsFile` over
it; the answers already carry the folder member that would then be filled in.

## A16 (T8, 2026-12-24): Owner review: the example screen ships with the sample, not in the engine's own pack
**Question:** Where does the example settings screen's layout file live, and whose code opens it?
**Options:**
- The engine's own UI pack (`packs/economicon.ui`, which already ships the navigation keys as data) with a
  view model in `Economicon.UI`: a game would get a working options screen for nothing. It cannot be done:
  that pack is loaded by callers which register no presentation def types - `Economicon.Platform`'s own
  window tests load it for its key bindings, and Platform cannot reference the UI assembly - and an
  unregistered def type is a content fault (`DefSet.Entries.cs`), so a screen def in that pack would break
  every such load.
- A pack of its own under `testmods/packs`, beside the layout packs of `m5-layout-files`: those stand in for
  a third-party mod's content, and this screen is a game's own.
- `samples/SettingsScreenPack` with the view model and the frame step in `samples/SampleScene.Presentation`:
  the sample is where this repo keeps what a game would write, the pack is committed and read by
  `econ content validate` like any other, and the sweep over every committed pack picks it up off disk.
**Chosen:** the sample. goal.md puts "the example screen" in scope and the engine's own driven screens
(`src/Economicon.RenderSmoke/CheckScreen.cs`) are built in code for reading and driving, so an example in
data belongs with the sample's presentation side; nothing in the engine names it.
**To change it later:** moving the pack is a folder rename and two paths (the sample's content item and the
test's folder); moving the view model into the engine would mean giving the engine a presentation def-types
module of its own, which only `econ` has today.

## A17 (T8, 2026-12-24): A choice setting is picked by one button per option, not from a list of names
**Question:** Which widget does a layout file give a setting that holds one of several named options?
**Options:** A list (`engine:list`) would be the natural one, and it cannot show option names: a list reads
its rows from a bound property, a bound list property is a `RowsOf<TRow>` of unmanaged rows
(`ViewModelMembers.KindOf`), and no column of such a row holds text. Tabs carry their labels in the layout
file but are one widget, so no tab has an ID of its own to be driven by. A button per option carries its
wording in the layout file, has a stable ID, and gives a command the view model declares.
**Chosen:** a button per option, with the setting's value in force shown in a text widget beside them. The
display setting is the exception: its options are the screens the machine has, which no file can name, so it
has one button that moves the window to the next of them and round to the first.
**To change it later:** a list of options would need a bound property that holds text rows, which is a change
to the view model generator; the layout file and the view model's commands would then be replaced by one
binding per setting.

## A18 (T8, 2026-12-24): The scale is typed into a field that starts empty and is taken once
**Question:** What does the field a whole-number setting is typed into hold, and when is what it holds put
into force?
**Options:** A field showing the value in force would be refused by its own range as soon as a digit is typed
onto it (typing 5 onto 100 reads as 1005), and nothing in the engine's own driving set selects a field's text
before typing, so an agent could change the setting once at most. A field that starts empty takes a number as
soon as it reads as one. Reading it every frame would put the typed number back into force every frame,
undoing a change made meanwhile by `econ settings set` or the control API.
**Chosen:** an empty field whose number is taken once, when the player types it
(`EditableText.Changed`/`TakeTheChange`, which is what the engine's own fields document for a view), with the
percentage in force shown in the text widget beside it.
**To change it later:** showing the value in the field as well would need an input that selects a field's
text, which the control API has no method for.

## A19 (T10, 2026-12-24): A kept value goes into its setting as the setting is declared, with no call to make
**Question:** How does a value the file was holding reach a setting declared after the file was read, now
that writing every kept value back unconditionally has been found to write such an ID twice?
**Options:**
- The registry hands each new declaration to the file that was opened over it, and the file puts the kept
  value in there and then. Nothing in the game has to call anything at the right moment, the kept value is
  gone from the file's hand before any save can write it, and a value the player sets later in the run is the
  one that is written. `SettingsFile.ReadWhatIsNowDeclared()` and the settings-file argument of
  `TextLibrary.UseTheLanguageSetting` have nothing left to do and are deleted.
- The write skips an ID the registry now declares, and the explicit call stays. One line, but a mod's saved
  value still only arrives if the game remembers to make that call after its mods are in, and the engine's
  only caller of it (the text library) never does for a mod declared after the texts load, which is the
  composition the goal's own example mod uses.
- The file read again after the content loads. Two reads of one file, and a value the player changed in
  between would be overwritten by the one on disk (A11 turned this down once already).
**Chosen:** the registry hands each declaration to the file. It is the only option that meets both halves of
the goal's "a missing mod's settings are kept" at once - the value in force in the run that declares it, and
one entry per setting in the file - without asking a game to call anything in the right order.
**To change it later:** the hook on the registry would go back to a method on the file for a game to call,
and the settings-file argument of the language setting would come back; both are unreleased API.
