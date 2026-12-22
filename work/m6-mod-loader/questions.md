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
