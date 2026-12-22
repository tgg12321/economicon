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
