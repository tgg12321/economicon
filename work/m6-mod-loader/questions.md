# Questions for the owner

No question has had to wait for the owner. The entries below are decisions taken along the way, for him to
reverse if he wants to.

## A1 (T2, 2026-12-22): A mod lists the parts it brings in one line of its own code
**Question:** How does a mod's code say which parts of it the game should load?
**Options:** The game could hunt through a mod's code for anything that looks like a part, which is what many
plugin systems do; a mod could be required to have one specially named part that points at the others; or a
mod writes one line listing them. Hunting is ruled out by the design and cannot tell a half-finished part from
a real one; a specially named part is a name a modder has to get exactly right, and a typo only says "not
found".
**Chosen:** A mod writes one line listing its parts. The game loads exactly those and looks at nothing else,
and when the line is wrong it says what is wrong with each entry: not a part at all, nothing there, or a part
the game cannot start on its own.
**To change it later:** The line each mod writes would change, so every mod would need editing, and the three
refusals and their tests would be rewritten. Nothing about saves or the run depends on it.

## A2 (T5, 2026-12-22): The code a pack carries is shown by a command of its own
**Question:** Should the content tool load a pack's code as part of its usual check, or only when it is asked
to?
**Options:** The usual check could load the code of every pack it reads, so one command says everything about
a set; or loading the code could be its own command beside it. Loading in the usual check means every pack
that was never meant to carry real code is loaded too, and a file that is not a program at all stops the
check with a message nobody wrote; naming the packs' code as its own command keeps the check about content
and gives the code its own answer, in the same shape, bounded and paged the same way.
**Chosen:** Its own command. It prints each code pack with its version and every program file it names, the
half of the game that file runs in, whether this host loaded it and why it did not, as text and as data.
Refusing a file that is not a program at all is the next task's work.
**To change it later:** The usual check would have to print the same section and refuse a file that is not a
program; nothing already written would have to be undone.

## A3 (T6, 2026-12-22): A mod may use a mod it names, but not one that mod names in turn
**Question:** When pack A declares a dependency on B and B declares one on C, may A's code be built on C's
assembly without naming C itself?
**Options:** Direct only - A must name every pack whose code it is built on, so what a pack may use is exactly
what its own manifest says, and a player turning C off is refused at load with A named. Transitive - A inherits
B's dependencies, which matches how compile-time references flow in some build systems but means a pack can
quietly come to depend on a pack it never named, and removing a dependency from B's manifest changes what A is
allowed to do.
**Chosen:** Direct only. It is the narrower rule and the one whose refusal message is actionable: the fix is
always "name that pack in this pack's manifest". It is also the one that can be widened later without breaking
a pack that already works, whereas narrowing from transitive would break packs.
**To change it later:** `PackCodeSet.Declares` would walk the declared packs' own dependencies instead of
matching one level, and a test for a three-pack chain would replace the two-pack one. No manifest or public
type changes.

## A4 (T9, 2026-12-22): Reading a file from a pack that was already closed is reported as an unreadable file
**Question:** When a host closes its packs and its code then asks for a file, should that be a new kind of
content error, or the existing "this file cannot be read"?
**Options:** A new kind (e.g. `PackWasClosed`) - precise, and a modder reading the error list would see exactly
what happened, but it adds a value to the public error vocabulary mods and tools switch on for a condition no
mod can cause or fix. The existing `FileUnreadable` with the message "this pack was closed before this file
was read" - no public change, the pack and the file are named either way, and the message says the rest.
**Chosen:** The existing kind. The condition is a host mistake, not a content fault: nothing a pack author
writes can cause it and nothing they change can fix it, so it does not earn a word in the vocabulary mods see.
Both pack shapes now answer it identically, which is the part that mattered.
**To change it later:** Add the value to `ContentErrorKind`, swap the one `Fault(...)` call in
`ContentPack.Read`, and update the refusal-scenario test that requires a scenario per named kind. No caller of
the loader changes.
