# Questions for the owner

## A1 (plan, 2026-12-21): The drawn rows to pass on both drivers are the four presentation rows plus the sprite load
**Question:** Which rows does "every existing drawn presentation benchmark row" cover?
**Options:** (a) only the four rows in the `presentation` suite that draw (`mesh-load`, `mesh-upload`,
`text-load`, `text-refill`); (b) those four plus `engine-render:sprites-load`, which also draws and is the row
`m4-frame-pacing` saw regress to a 21.52 ms maximum at one frame in flight.
**Chosen:** (b). `presentation:input-frame` draws nothing and is left out; `engine-render:sprites-load` lives in
another suite but is a drawn row at the same resolution, and it is the row most likely to show a frame-pacing
change, so excluding it would leave the fix unproven where the evidence already points. T6 and T7 name all
five.
**To change it later:** one row dropped from two acceptance criteria and from the final run commands; minutes.
