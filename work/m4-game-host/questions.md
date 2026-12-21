# Questions for the owner

## A1 (T1, 2026-12-21): Owner review: Keep the picture on the program's starting thread
**Question:** Where should drawing and events run while a game step is busy?
**Options:** Main owns both, or another worker prepares pictures and main presents them. SDL requires main for Mac windows and the window creator for acquiring pictures. A separate worker needs an extra transfer (T1 decision).
**Chosen:** Keep drawing and events together on main everywhere. Run the session separately. Ask for display drivers only with windows because the offscreen default failed to present on Windows.
**To change it later:** Split drawing from presentation, rework the lifetime checks and measure the additional transfer.

## A2 (T2, 2026-12-21): Count a response only when a view marks its picture
**Question:** What tells the host a picture actually responds to a press?
**Options:** Count every new press as a response, which would include ignored input, or have the drawing view say it responded.
**Chosen:** A view marks the response while drawing. The host checks the pump saw a key or mouse press. Held buttons alone leave both numbers empty. The hidden window checks the actual colours.
**To change it later:** Update the frame callback, report and marker checks together.

## A3 (T3, 2026-12-21): Keep space for every accepted order until its scheduled tick is read
**Question:** What if the picture side falls behind reading submission results?
**Options:** Reusing space after sending could overwrite an unread target. Keeping the slot refused the next order at capacity one while preserving both the original bytes and tick 2 in the held-tick test.
**Chosen:** Keep the slot and refuse new orders explicitly until the caller reads results in order. A stop ends play and does not run extra ticks to drain orders.
**To change it later:** Change the driver receipt storage and the code collecting results on the frame thread.

## A4 (T4, 2026-12-21): Give each newly opened view fresh publication buffers
**Question:** Can a closed view immediately lend its reader to another world or view?
**Options:** The world takes removal at the next copy, so a final write can still be in flight. Waiting for a removal acknowledgement could stall a frame. A fresh reader costs setup memory and rejected both duplicate and post-close reuse in the lease test.
**Chosen:** Require a fresh handover per registration, including reopening. Copy the latest complete pair only when it changes. Keep interpolation optional and limited to consecutive aligned ticks.
**To change it later:** Provide a safe retirement signal from the publisher before allowing another claim.

## A5 (T5, 2026-12-21): Offer half, normal and double speed and resume at a chosen speed
**Question:** How should a slow game step or a pause affect the next step?
**Options:** Keeping elapsed time ran a second step immediately after a long one. Starting fresh kept the full interval and let the picture keep moving during pause.
**Chosen:** Offer 10, 20 (normal) and 40 steps per second. Start a fresh interval after an overrun or speed request. Pause and resume can both take effect between the same two steps.
**To change it later:** Update the host rates, waiting rule and timing tests. World steps and saved data stay the same.

## A6 (T6, 2026-12-21): Give bound orders the local player's slot at startup
**Question:** Which player issues orders from a single set of bindings?
**Options:** Choosing at startup uses one action table and preserved slot 1 on both input paths. Separate tables would need a rule for which player receives each device.
**Chosen:** Use one local slot, default zero. Explicit orders can still name any session slot.
**To change it later:** Route resolved input to separate players before queuing. The session and queue already carry the slot.

## A7 (T7, 2026-12-21): Owner review: Use Vulkan for the Windows host timing run
**Question:** Which driver and frame queue should the host benchmark use?
**Options:** The default Direct3D 12 exceeded 13.9 ms twice. Vulkan with a single offscreen frame in flight finished every frame within 2.13 ms in verification.
**Chosen:** Select Vulkan for this command only. Wait on each frame's own GPU fence in the benchmark so delayed timing cannot be attributed to a newer press.
**To change it later:** Select the other driver for a comparison run. Multiple outstanding responses would need timestamp history by submission number.
**Owner:** Approved by the owner 2026-12-21; the Direct3D 12 frame-limit fix becomes follow-up goal m4-d3d12-frame-budget, before m4-frame-bench.

## A8 (T8, 2026-12-21): Finish the picture when the window asks to close
**Question:** When does the main loop learn to exit?
**Options:** Disposing inside the event pump would invalidate the current picture and caller-owned views. Returning a persistent stop flag lets the loop finish and release those views normally.
**Chosen:** Signal the simulation immediately, suppress mapped commands and expose StopRequested to the caller. Dispose between frames.
**To change it later:** Update GameHost, its public declaration and the close tests and smoke loop.

## A9 (T9, 2026-12-21): Count refused mapped orders in the picture that shows the input
**Question:** How can a game see a full order queue without losing a picture?
**Options:** Throwing from mapped submission prevented frame 6 from drawing. A count on the reused report lets drawing continue and retains the existing capacity warning.
**Chosen:** Expose RefusedOrders on the report and in JSON. Keep the direct QueueOrder exception for callers submitting their own orders.
**To change it later:** Update the host report, API declaration and MappedOrder checks.
