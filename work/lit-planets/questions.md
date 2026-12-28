# Questions for the owner

## A1 (T4, 2026-12-27): A lit mesh is solid-coloured; one with a picture on it waits for a game that needs one
**Question:** Should the engine also gain a lit mesh material that samples a texture, beside the lit solid one?
**Options:** Add both now - four compiled shader variants instead of three, a second set of pixel tests, and a
combination nothing in scope draws: the planet's surface is coloured per cell, not from a picture. Add the lit
solid one only and keep the unlit textured one as it is - the goal's *Scope* names "the engine shaders these
need" and *Out* names "anything only one game would want".
**Chosen:** The lit solid material only. A mod or a game that asks for a lit textured mesh is refused with a
reason that names the fault, rather than drawn unlit and silently wrong.
**To change it later:** One more compiled shader variant beside the three that exist, its pipeline, its entry
in the shader catalogue and its own pixel tests. Nothing already built would be redone.

## A2 (T5, 2026-12-27): Per-cell colours, heights and glows are read by the lit material only
**Question:** Which materials may read a per-cell record set?
**Options:** Every mesh material, lit and unlit - each shader then needs the lookup, the binding and the cell
number attribute, and the unlit ones gain a cost and a failure mode for a case nothing in the repo reaches.
The lit material alone - the records carry a height along the normal and a glow, both of which only mean
something once a surface is shaded.
**Chosen:** The lit material alone. A record set handed to an unlit material is refused with a reason that
names the fault.
**To change it later:** The lookup and the cell-number attribute added to the unlit shaders, and the
refusal replaced by a test of the new behaviour. The record set's own layout and upload path would not change.
