# Questions for the owner

None parked. Assumptions taken while working are recorded here as they are made.

## A1 (T2, 2026-12-16): Owner review: each column type gets its own number in the saved form, 1 to 11
**Question:** How should a table store's saved bytes say what a column holds and how wide its values are?
**Options:** A widened one-byte-per-column code table (no new bytes, the three lockstep types keep their
numbers so existing saves and hashes are untouched, width follows from the code); a parallel width table (one
more byte per column in every table, which would change today's bytes, and a code and width that can disagree);
a flags byte splitting type and width across one byte (same cost, same disagreement to check for). The evidence
and the full comparison are in progress.md under the T2 decision record.
**Chosen:** the widened code table, blocks packed with no padding between them.
**To change it later:** the numbers are part of the saved form, so changing their order or meaning would need a
new form version and a reader for the old one. Saved worlds written before the change would have to be read
through that reader or re-created.
