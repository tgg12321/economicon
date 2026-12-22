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
