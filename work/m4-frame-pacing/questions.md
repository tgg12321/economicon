# Questions for the owner

## A1 (T1, 2026-12-20): Check for finished frames on a separate thread
**Question:** How can the engine see a completed frame while still sending the next one?
**Options:** A blocking wait stops new submissions on Direct3D 12. Checking only when drawing again can miss the finish time by a whole frame.
**Chosen:** Let one thread check in order while work is outstanding, sleeping when idle. This uses CPU time but lets drawing continue. See T1 measurements.
**To change it later:** Replace the watcher loop and repeat timing and overlap tests.
