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

## A3 (T3, 2026-12-20): Reserve one extra block so the upload thread can work ahead
**Question:** How much memory should wait for texture transfers?
**Options:** Two blocks stall the third full upload. One per frame plus a spare takes 4, 6 or 8 MiB with the default upload limit.
**Chosen:** Per-frame capacity plus a spare. The three-frame test can keep loading without recycling a block early.
**To change it later:** Adjust the pool size in TextureUploads, update RendererSettings documentation and repeat the upload tests.

## A4 (T4, 2026-12-20): Show the latest finished frame beside the one just submitted
**Question:** What should a report show while the graphics card is still busy?
**Options:** Waiting for every result loses overlap. Showing the last observed result can repeat or skip a sample between reports.
**Chosen:** Show both frame numbers and use zero until the first result. Offer an explicit wait for callers needing the final time. The benchmark will collect each sample separately in T6.
**To change it later:** Update FrameReport, the completion handoff and timing consumers.

## A5 (T5, 2026-12-20): Allow cleanup once the last uploader has stopped
**Question:** Which renderer should finish a pending texture write before disposal?
**Options:** The creator can miss another renderer's write. The active writer can wait for its own work and knows when its upload thread stops.
**Chosen:** Track the active writer. After shutdown, allow disposal even if some pixels never reached the graphics card.
**To change it later:** Revise texture ownership and repeat the shutdown and two-renderer tests.

## A6 (T6, 2026-12-20): Keep recent frame times for the benchmark
**Question:** How can a benchmark read every result when several frames finish together?
**Options:** Sampling the latest value missed intermediate IDs in a five-frame experiment. Waiting after every submission removed overlap in the art scene.
**Chosen:** Keep one interval per frame slot, read all new IDs after each submission and wait once at the end.
**To change it later:** Replace the time lookup and the collectors in the benchmark and art scene.

## A7 (T9, 2026-12-20): Let a frame take ready pixels while the uploader handles new work
**Question:** How should the two threads pass finished work to each other?
**Options:** Sharing a lock stalled a frame twice on Windows. Skipping a busy lock can postpone ready work. A queue with a single writer and reader needs one extra list to retry cancelled work.
**Chosen:** Give each thread its own end of the queue. Keep cancelled rows with the frame thread and signal the worker when blocks are free.
**To change it later:** Revise the texture queue and retry path together and rerun the contention, allocation and pixel tests.
