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

## A2 (T4, 2026-12-11): A snapshot numbers the stores in the world's own store order
**Question:** Should the ID table's store section number a world's stores in the order its modules
registered them, as goal.md words it, or in the world's own store order?
**Options:** The order the modules registered them in is not kept anywhere: `WorldStores.Of` sorts the
stores by their ID at the world's build and keeps the array in that order
(src/Economicon.Sim/WorldStores.cs:60-90), which is also the order `HashTrail` lists them in
(src/Economicon.Sim/HashTrail.cs:60-80) and the order every store-by-store comparison between two runs
already uses. Keeping registration order as well would mean a second list on every world, and two worlds of
the same modules in another module order would then give the same stores different dense IDs, which is the
thing a dense ID table exists to stop. The world's own order gives one world one numbering whatever order
its modules registered, and matches the trail a loaded world is compared against.
**Chosen:** dense ID 0 to one less than the store count, in the world's own store order (ordinal ID order),
which `World.GetStore(int)` and the hash trail both walk. `WorldSnapshot.Ids`' `engine:stores` section and
`WorldSnapshot.GetStore(int)` are in that one order.
**To change it later:** the snapshot's store numbering and T6's byte form would move, and a world would have
to keep its registration order; nothing outside the snapshot reads these dense IDs yet.

## A3 (T6, 2026-12-11): Copies are packed quickly rather than as small as they could be
**Question:** Which compressor and which of its levels packs a snapshot, given that a copy is taken every
hundred ticks and the packing has to finish before the next one starts?
**Options:** Measured on the owner's PC in Release on a copy of `autosave-load`'s world (36,524,528 bytes),
`tmp/compress-bench/`: Brotli quality 1 writes 80.1% of the bytes in 67 ms; Brotli quality 4 writes 75.1% in
283 ms; Brotli quality 5 writes 55.3% in 1,020 ms; Brotli quality 11 writes 50.7% in 56 s; deflate's fastest
level writes 83.1% in 227 ms and its best 64.2% in 1,587 ms. A hundred ticks of that world is about 400 ms of
wall time, which is all the time a copy has before the next one is taken, so only Brotli quality 1 and
deflate's fastest level finish in time, and of those Brotli is three times faster for a smaller file.
**Chosen:** Brotli at quality 1, with a window of 4 MiB, one compressor a copy flushed at each chunk's end.
A copy of that world writes 29,251,025 bytes in 76 ms and allocates 32 bytes whatever the world's size.
**To change it later:** two constants in `SnapshotChunks` (the quality and the window). The byte form does
not move: it carries no compressor or level, so a copy written at another quality reads back through the same
reader. A file written before the change still reads, because Brotli reads any quality it wrote. What would
have to be redone is the numbers in progress.md and `autosave-load`'s baseline, since both the save's time
and its size would move.
