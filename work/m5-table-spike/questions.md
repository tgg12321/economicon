# Questions for the owner

## A1 (T3, 2026-12-21): A value too wide for its column is cut off, not shortened with dots
**Question:** What does a table do with a value wider than the column it sits in?
**Options:** Clip it (keep the whole text and its full width, and let whoever draws it cut the pixels at the
column edge) or truncate it (shorten the text itself, with or without an ellipsis). Clipping keeps the cell's
text and width the value's own, which is what `LaidOutRect` already documents for every widget, and leaves the
choice of an ellipsis to the screen. Truncating needs a rule per column kind (where to cut a negative number,
whether to keep the decimal point) and bakes it into the engine.
**Chosen:** clip. The cell's text and `TextWidth` are the whole value's; the drawer clips to the rectangle.
A separate, hard limit stays: 32 characters a cell, which is the fixed stride the storage record chose, and
text longer than that is cut to it (every `long` and every `Fixed64` fits well inside it).
**To change it later:** an ellipsis or a per-column character limit is a change in the cell builder and its
tests only; nothing outside the table reads the cut text.

## A2 (T4, 2026-12-21): Owner review: a source counts how often each row changed, so any number of tables can read it
**Question:** Where does the "this row changed" news live: in the source per row, or in the ranges it reports?
**Options:** A change count per row inside `RowSource`, bumped by `ReportChanged` and compared by each table
against the count it last read that row with (4 bytes a row, 40 KB for 10,000, nothing clears it, so two
tables over one source both see every change); or the reported ranges themselves, consumed by the next layout
(nothing held per row, but a second reader empties the news for the first, and a row that changed while it was
off screen shows stale text unless every layout also sweeps its slots); or one bit a row, cleared on read
(1.2 KB, but clearing it is what breaks a second reader). The measurements are in the decision record in
progress.md: per-row marking formats 58 to 66 cells a frame where ranges format all 504 when the changes are
scattered, and is 2.5 times faster; a list of sixteen ranges is twice as slow as rebuilding everything.
**Chosen:** the count per row. It is the only option that two readers can share, and the extra 40 KB for
10,000 rows is a sixth of what the table's text ring already holds.
**To change it later:** `ReportChanged` keeps its signature either way, so a game or mod source would not
change; what would be redone is the array inside `RowSource` and the slot bookkeeping in the table's cell text.

## A3 (T6, 2026-12-22): Text sorts on the characters a cell can show, so values alike that far tie
**Question:** A text column's sort key has to be copied out before the sort, because the span a source answers
with is valid only until the next read. How much of each value is copied?
**Options:** the whole value, which means an array sized by the longest text any source might hold and a copy
of every character; or the first `CellText.CharactersPerCell` (32) characters, the same cut the cell itself
shows, which is one fixed slot per row in a buffer the table already sizes that way.
**Chosen:** the 32 characters a cell shows. Two values that are alike for 32 characters also look alike in the
table, so a tie there is what the owner would see anyway, and the key buffer stays the one fixed shape the
table's text ring already uses (no allocation on the frame path). Nothing in the repo puts text that long in a
table column.
**To change it later:** the key buffer in `RowOrder` grows to the longest value, which means measuring the
source's text once before each sort and re-allocating when it grows; the comparison itself is unchanged.

## A4 (T6, 2026-12-22): A reported value change does not re-sort the table by itself
**Question:** When a source reports that rows changed, should the table re-sort, or keep the order until it is
asked to sort again?
**Options:** re-sort on every reported change, so the order is always right for the current values but a frame
that changes rows pays a sort it may not need (516–1,231 µs at 10,000 rows, measured in this entry's decision
record); or keep the order and re-sort when the caller asks, so a frame pays only for what it wants.
**Chosen:** keep the order. The caller knows whether the order matters this frame; a table scrolled away from a
changed row does not need a new order, and a screen that wants one calls `SortBy` again, which is the fast
reuse path (69–151 µs) when the column and direction are unchanged. A table that re-sorted itself would also
make rows jump under the pointer while values tick.
**To change it later:** the table would sort inside `LayOut` when the source reports a change, which is one
call added there; nothing in the public surface changes.

## A5 (T7, 2026-12-22): Owner review: the table's speed limit is set far below what you asked for
**Question:** Should the table scenario keep goal.md's provisional 1 ms median, or be tightened to what the
twelve Release passes on the owner's PC actually measured?
**Options:** keep 1 ms, which would let the frame get 150 times slower before the check noticed, and leave the
99th percentile and the maximum unstated as art-load does; or follow the suite's convention and tighten all
three from the measurements (median 6.4–6.8 µs, 99th percentile 64.9–124.9 µs, slowest frame 0.736–1.503 ms,
every slowest frame a frame that sorted).
**Chosen:** tightened, to a median of 50 µs, a 99th percentile of 300 µs and a maximum of 3 ms. 50 µs is 7.5
times the slowest median measured rather than the convention's 1.9 times, because these are frames of
microseconds sharing cores with the owner's game, and the baseline comparison already reports a change of a few
percent. The maximum stays under half design section 9's 6.9 ms frame, so a sort that would eat a frame fails
the pass. The reasoning and the measurements are in progress.md's T7 entry.
**To change it later:** a budget may be tightened by any agent but loosened only by the owner, so if the table
grows work later (varying row heights, a scale factor, GPU drawing in `m5-layout-tree`) and the frame honestly
costs more, the owner is the one who raises these three figures. The alternative was to leave them loose now
and tighten after the next child, which would have left this goal with no limit that bites.
