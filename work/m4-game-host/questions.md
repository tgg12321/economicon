# Questions for the owner

## A1 (T1, 2026-12-21): Owner review: Keep the picture on the program’s starting thread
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
