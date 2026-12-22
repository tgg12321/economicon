# Questions for the owner

No question is parked: no task is blocked on you.

## A1 (T3, 2026-12-22): The ARM Linux machine renders no sample picture of its own
**Question:** Does the check job's fourth machine, ARM Linux, capture and compare the sample's two pictures
as Windows, Linux x64 and the Mac do?
**Options:** (a) Capture on the three systems the goal names, and leave ARM Linux to the gate and the
cross-machine hash comparison it is in the matrix for. (b) Capture on ARM Linux too, which needs two more
committed references, their provenance and their own repeated-capture evidence - work the goal does not ask
for and whose pictures nobody has looked at.
**Chosen:** (a). The goal states Windows x64, Linux x64 and macOS ARM64 on every push and exactly six stored
references, and it never names ARM Linux; that machine joined the matrix for the x64 against ARM64 equality of
the hash trail, which this goal leaves untouched. Each of the three named systems still fails if it cannot
render, and no platform the goal names is skipped.
**To change it later:** Two reference PNGs with provenance, a repeated-capture measurement on that machine and
one flag in the check matrix that turns its capture steps on. No comparator or helper change.
