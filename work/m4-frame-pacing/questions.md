# Questions for the owner

## A1 (T1, 2026-12-20): Check for finished frames on a separate thread
**Question:** How can the engine see a completed frame while still sending the next one?
**Options:** A blocking wait stops new submissions on Direct3D 12. Checking only when drawing again can miss the finish time by a whole frame.
**Chosen:** Let one thread check in order while work is outstanding, sleeping when idle. This uses CPU time but lets drawing continue. See T1 measurements.
**To change it later:** Replace the watcher loop and repeat timing and overlap tests.

## A2 (T2, 2026-12-20): Let the graphics backend keep earlier sprite data safe
**Question:** How should overlapping frames keep their sprite data separate?
**Options:** Preallocate a pair of buffers per frame slot (24 MB at three slots)
or let SDL choose fresh storage when needed (exact pixels and zero managed bytes).
**Chosen:** Let SDL handle both writes so the renderer needs no separate slot bookkeeping.
**To change it later:** Allocate both buffers per slot and pass the slot to upload and draw.
