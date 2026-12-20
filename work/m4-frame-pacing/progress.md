# Progress

## 2026-12-20 UTC - Planned 7 tasks

Base 4fde4531 includes pack art and text. The renderer currently finishes the whole
frame before returning texture blocks. Changing just the wait would permit reuse
too early. T1 isolates the potentially blocking backend question and measures
the old path. T2 and T3 protect the two upload paths before T4 turns on overlap.
T4 owns the first safe end-to-end implementation and the changed heavy-frame test.
T5 covers failure and disposal combinations. T6 verifies the benchmark observes
each completion, then T7 uses it to choose the default and confirm the budgets.

Record public API additions when their consumers land. No settings, baseline,
package or guardrail change is planned. Use the agent job and keep the full
local check for when the owner is not gaming, per goal.md.
