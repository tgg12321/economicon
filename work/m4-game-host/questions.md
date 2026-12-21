# Questions for the owner

## A1 (T1, 2026-12-21): Owner review: Keep the picture on the program’s starting thread
**Question:** Where should drawing and events run while a game step is busy?
**Options:** Main owns both, or another worker prepares pictures and main presents them. SDL requires main for Mac windows and the window creator for acquiring pictures. A separate worker needs an extra transfer (T1 decision).
**Chosen:** Keep drawing and events together on main everywhere. Run the session separately. Ask for display drivers only with windows because the offscreen default failed to present on Windows.
**To change it later:** Split drawing from presentation, rework the lifetime checks and measure the additional transfer.
