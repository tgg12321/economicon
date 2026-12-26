# Questions for the owner

## A1 (T5, 2026-12-25): Owner review: The yard becomes a mod's screen, so a plain game has four
**Question:** Where should the yard screen and the buttons that open it live, now that they show with no mod
loaded?
**Options:** Leave the yard in the game's own pack and hide a button whose screen no pack declares - but the
game's pack does declare the yard, so its button would still show on every screen, which is the fault.
Move the yard screen and its four buttons into a sample mod, which is how the sample code mod already adds
its own screen and its own button to another pack's screen.
**Chosen:** Move them into a sample mod. It is what the goal asks for in plain words ("the yard's button only
when a loaded mod provides that screen"), it needs no engine change, and it leaves the game's own pack with
the four screens the goal counts pictures of. The consequence is that the workshops the renderer draws are
only reached with that mod loaded; the renderer itself is untouched.
**To change it later:** Moving the screen and its buttons back into the game's pack, one file, no code.
