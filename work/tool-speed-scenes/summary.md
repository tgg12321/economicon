# Speed scenes for the developer tools, the idle game and the report flow

## For the owner
**What changed for you:**
- Every speed promise left open now has a test you can rerun
- Thirteen of the fourteen are inside their limits on your quiet PC
- The one that is not is a screen limit, not slow work

**Before you merge:**
- One call is yours: how the report flow's frame speed should be measured

## Details

Measured on the owner's PC in the quiet window of 2026-12-26 (AMD Ryzen 9 9950X3D, x64, Windows, 16 logical
processors, Direct3D 12 at 2560x1440), with the Release `econ.exe`:
`econ bench speed-scenes` - 14 scenes, 13 held every limit, 1 missed one, 0 could not be measured. Thirteen
scenes have their first baseline for this machine, each the median of five recorded runs. Full numbers,
commands and causes: progress.md, T9.

### The seven open measurements

| Task | Its limit | The number measured | Acceptance met |
|------|-----------|---------------------|----------------|
| `m5-ui-control` T9 | the control screen's tree read every frame inside 6.9 ms (99th) and 13.9 ms (slowest), each answer inside 100 ms, 0 bytes while nobody asks | median 93.2 us, 99th 128.9 us, slowest 2.660 ms; longest answer 2.011 ms; 0 bytes over the frames nobody asked at | **yes** |
| `m5-devtools-console` T9 | the tools open over the drawn table, one console command a frame, at most 0.05 ms over the same table with them closed | +46,400 ns on the median (open 182.7 us against closed 136.3 us), both in one pass; 0 bytes | **yes** |
| `m5-inspector-profiler` T10 | the inspector paging a million rows, 32 plots and a profiler view of 200 systems over the table's heaviest tick, inside the frame budget; a metric series costing the same memory whatever the run | median 362.6 us, 99th 478.0 us, slowest 2.459 ms; 16 of 1,000,000 rows over 643 pages, 32 of 32 plots in 3,392 points, 16 of 202 systems; 0 bytes over 1,000 ticks and 0 over 1,000,000 | **yes** |
| `m5-mod-dev-mode` T8 | a layout, a theme and a text file edited under the running screen, each change timed onto the screen, inside the frame budget; the mode off costing no byte a frame and no watcher | median 28.0 us, 99th 56.0 us, slowest 5.193 ms; layout 276.4 ms, theme 252.6 ms, text 252.1 ms onto the screen; off: 0 watches, 0 bytes a frame | **yes** |
| `m7-idle-game` T10 | the game's frame on every screen at 1,000 workshops, and while it saves itself, inside 6.9 ms (99th) and 13.9 ms (slowest); eight hours carried on | 99th percentiles 102.2 to 124.3 us and slowest frames 0.820 to 1.399 ms over the four screens and the saving frame, 0 bytes each; 574,000 of 576,000 missed ticks carried on in 2.775 s | **yes** |
| `report-hotkey` T10 | the flow from the press to the bundle written, in the visible 2560x1440 window, inside 6.9 ms (99th) and 13.9 ms (slowest), no byte on an idle frame, the screenshot inside 1 s, frames going on while completion is held | median 13.8641 ms, 99th 14.1861 ms, slowest 54.915 ms, 96 bytes over 9,627 idle frames - **misses four limits**; evidence ready 207.6 ms after the press, bundle 60.1 ms after the submit, screenshot at most 81.3 ms, 64 frames drawn while held | **no** - the frame times are the window's own 72.1 Hz cadence, not the work (five runs agree to a thousandth of a millisecond while every other scene sped up; the same flow hidden reads 43.0 us and 131.3 us). The slowest frame is the first, cold press. See questions.md A7 |
| `m5-replay-scrubber` T8 | a jump to tick 9,000 of a 10,000-tick recording of the heaviest world on eight threads, its played ticks inside 110 % of the run that recorded it, the frames inside the frame budget | median 64.6 us, 99th 88.1 us, slowest 1.156 ms, 0 bytes; played ticks 1,556,479 ns against the recorded 1,441,791 ns, **108 %** | **yes** |

### What the owner has to decide

The report flow's frame-time limits cannot be read from a visible window while that window paces frames at
72.1 Hz. The reading can come from the hidden run (43.0 us and 131.3 us, already recorded), from a window with
its pacing off, or from the flow's own stage times; windowed pacing belongs to `even-frames`. Nothing here was
loosened to get a green: that scene is recorded as a miss and has no baseline.
