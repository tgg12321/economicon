# Questions for the owner

Nothing is parked. The one choice `goal.md` reserves for the owner (a different state layout, if copying the
stores at a tick boundary cannot meet the budget) is parked by T1 only if its measurement says so.

## A1 (planning, 2026-12-10): The copy in memory and the compressed file are two layers, built in that order
**Question:** Does the snapshot exist as an in-memory copy of the stores before it is chunked and compressed,
or is it only ever bytes written straight through a compressor?
**Options:** One layer (copy and compress in one pass) is fewer parts and one less copy of 32 MB, but it puts
the compressor's choice, the chunk format and the background worker inside the same task as the store
read-back and the continuation check, and the compressor is not chosen until T6's benchmark. Two layers (a
snapshot object over pooled store-byte buffers, then a chunked compressed form written from it) match
`goal.md`'s *Approach* steps 3 to 5 and the epic's split of the boundary copy from the background work, let
T4 and T5 land green and tested before a compressor is picked, and keep the "same bytes as the hash" check on
bytes nothing has compressed.
**Chosen:** Two layers. T4 builds the snapshot in memory over reused buffers; T6 writes and reads it as
chunks; T7 moves the writing to the host's thread. The plan's task boundaries follow that split.
**To change it later:** T4's and T5's public shapes and their tests would be rewritten; the stores' read-back
(T3), the compressor choice (T6) and the worker interface (T7) would stand as they are.
