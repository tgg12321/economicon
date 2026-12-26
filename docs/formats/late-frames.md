# A late frame and why it was late

A game on this engine draws at the pace of the screen it is on: 144 pictures a second at 2560x1440 is a frame
of 6.9 ms, and a frame that misses one refresh of such a screen reads as 13.89 ms (design section 9). A frame
that comes in over the budget its game set is a *late frame*, and the engine says why it was late rather than
leaving a reader to guess: the frame's own numbers are read on every frame, and one judgement over them names
the cause.

A game arms the counting with `GameHost.CountLateFramesOver(budget)`, at any point of a run and between
frames. From then on every frame is judged against that budget, each late one is counted under its cause, and
the latest late frame is named with the cause it was put down to. It needs no profiler and keeps nothing per
frame: a frame costs the counting one judgement over numbers it has already read, and no frame allocates.
`GameHost.CaptureHitchesOver(budget)` is the other half of the same picture and is not this: it keeps the
profiler zones one slow frame was in, which says what that frame was doing, while this says why the frames of
a whole run were late.

Both reach a reader through the frame report: `HostFrameReport.LateFrames` and
`HostFrameReport.WhereTheFrameWent` in code, and the `lateFrames`, `whereTheFrameWent`, `slowestView` and
`firstPicture` objects of `HostFrameReport.ToJson()`, which is what the control API serves as `host:frame`. The frame's own numbers are
of that frame alone and are read again on the next pump; the counts are of the whole run. A reader that keeps
a frame's numbers past the next pump copies both out with them.

## Where the frame went

`whereTheFrameWent` holds the frame's own wall clock in parts, every one of them in milliseconds. It is
always there, whether or not a game armed any counting.

| Field | What it is |
|-------|------------|
| `cpuTimeMilliseconds` | What the whole host frame cost the thread that owns it: pump, views, submission, sound and attribution. This is what a budget is compared against. |
| `waitedForAFrameInFlightMilliseconds` | How long of that the frame blocked at its start on the oldest frame the GPU had not finished. |
| `waitedForTheWindowsNextImageMilliseconds` | How long of that the frame blocked in its submission on the window's next image, which is where a frame waits for the screen's refresh. |
| `collectionPauseMilliseconds` | How long of that the runtime held the managed threads stopped to collect. |
| `processorTimeMilliseconds` | How much processor time the operating system gave the frame thread over the frame, or `null` where the platform cannot say. Less than the frame's own work means the thread was ready and off a processor for the difference. |

The processor time is answered on Windows and nowhere else today. It is the frame's own CPU cycles over a
rate the thread's two running totals give between them, measured to within about two per cent, so a frame the
thread ran throughout can read back a shade longer than the frame itself.

## The slowest view

`slowestView` names the view that took the longest of this frame's drawing, with what that view's own
drawing cost the frame thread. It is `null` where no view drew. Each view also draws inside a profiler zone
of its own, named by the same `pack:name` ID, so the zones a hitch capture keeps say which view a slow frame
was in the way they say which module's system a slow tick was in. Those zones are compiled out of a shipped
build; this is not, so a run that ships still names the view.

```json
"slowestView": { "view": "economicon.ui:screen", "cpuTimeMilliseconds": 0.41 }
```

It says which view drew longest, nothing more. A frame where every view is quick still names one, and a
frame late from waiting for the screen names the view that drew longest in it, which is not what made it
late. Only a frame put down to `the-engines-own-work` is one the view it names is to blame for.

## The first picture

`firstPicture` is what the run's very first picture came out as, kept unchanged for the rest of the run, so a
reader asking a long-running window how its opening went gets an answer. The engine's own one-off work - the
pipelines, the buffers and the one texel every filled rectangle is drawn from - is built before any frame is
begun, so a first picture that skipped a draw or left something on its way to the GPU is the game's own
content still loading, and says which.

| Field | What it is |
|-------|------------|
| `frame` | The submission that picture became, which is 1 for a host whose first frame drew it. |
| `spritesDrawn` | Sprites it drew, which is how much of the picture it held. |
| `spritesSkipped` | Sprites it could not draw because their pictures had not reached the GPU. |
| `texturesStillToReachTheGpu` | Textures whose pixels were still on their way when it was shown. |
| `meshesStillToReachTheGpu` | Meshes whose vertices were still on their way when it was shown. |

```json
"firstPicture": { "frame": 1, "spritesDrawn": 1, "spritesSkipped": 0, "texturesStillToReachTheGpu": 0, "meshesStillToReachTheGpu": 0 }
```

It is `null` only before a run has submitted a picture at all.

### What these counts claim, and what they do not

`spritesSkipped` says how many of the sprites **that picture was given** went undrawn because their texture
had not reached the GPU. Read it beside `spritesDrawn`: skipping 8 of 9 and skipping 8 of 8 are different
openings, and a count of 0 can equally mean a picture that was given no sprite at all.

It does not claim that the game's content was ready, and a game must not read 0 as a promise that it was:

- **A frame never waits for an upload** (design section 4.2). Art is read and decoded on a thread of its own,
  and each frame carries at most `RendererSettings.UploadBytesPerFrame` of it to the GPU, so a window that
  opens quickly opens before its art has arrived and draws on until it has. The build a game ships reaches
  its first frame sooner than a development build and so skips more of it.
- **Nor that the simulation had published anything to draw.** The first frame can be begun before the first
  publication, in which case the picture is given no sprites of the game at all and both counts read 0.

Both are races between the frame thread and the threads beside it, and neither is held up for. A game that
wants its first picture to hold its content shows a loading screen, or waits for its own content before it
opens the window; the engine promises only that none of *its own* one-off work is what the picture is
waiting for. That part is exact, and holds whatever the machine is doing: a filled rectangle is drawn from a
texel the renderer carries to the GPU as it is built, so it is never skipped.

## The late frames

`lateFrames` is `null` on a run that armed no counting, which is how a reader tells a run that judges no
frame from one that judged its frames and found none late.

| Field | What it is |
|-------|------------|
| `budgetMilliseconds` | What a frame has to stay inside not to be late, as the game set it. |
| `total` | Frames of this run that went over it, whatever they were put down to. |
| `latestFrame` | The submission the latest late frame became, or `null` while no frame has gone over. |
| `latestCause` | What that frame was put down to. `not-late` while no frame has gone over. |
| `latestSlowestView` | The view that took the longest of that frame's drawing, in the shape above, or `null` while no frame has gone over and for a late frame that drew no view. |
| `causes` | How many frames of the run each cause took over the budget. The counts sum to `total`. |

The latest late frame stays named while later frames meet the budget: a reader asking between two of them is
asking what the last late frame was, not what the newest frame was.

## The causes

Exactly one cause is named for a late frame. Each step of the judgement takes one span out of the frame and
asks whether the frame would have met the budget without it, in this order, which leaves the engine's own
work last.

| Cause | What it means | What it does not claim |
|-------|---------------|------------------------|
| `waiting-for-the-screen` | The frame met the budget once the waits for the window's next image and for a frame in flight were out of it: the display's own pacing. | Not that the display was at fault. A run that holds its pace waits here on nearly every frame; it is only a cause when the frame also went over. |
| `a-collection-by-the-runtime` | The waits do not account for it, but the runtime's pause does: a collection landed in this frame. | Not which collection, nor what allocated. The pause is this frame's share of the runtime's own total. |
| `no-processor-for-the-thread` | Nothing outside the engine accounts for it, and the thread was given less processor time than the budget: it was ready and something else on the PC held the processor. | Not what else held it. Another program, another thread of this one, or the operating system itself all read the same. |
| `the-engines-own-work` | The frame thread was given more processor time than the budget: the engine's own work went over on its own, however long the frame also waited. | Not which part of the engine, beyond the view `latestSlowestView` names. The zones of a hitch capture say the rest. |
| `not-explained` | The frame went over and none of the causes above accounts for it. | Nothing at all, and that is the point: a platform that cannot say how much processor time the thread was given reads every late frame as this, rather than letting a run blame the engine for time it cannot see. |
| `not-late` | Only ever `latestCause`, and only while no frame of the run has gone over the budget. | It is no cause of a late frame and is never one of the `causes` counts. |

A frame judged against a budget it is exactly equal to is not late: the comparison is strictly over.

## An example

A frame of a run that has drawn a while on a busy PC, with the counting armed at 14.5 ms:

```json
{
  "whereTheFrameWent": {
    "cpuTimeMilliseconds": 6.93,
    "waitedForAFrameInFlightMilliseconds": 0.0,
    "waitedForTheWindowsNextImageMilliseconds": 5.81,
    "collectionPauseMilliseconds": 0.0,
    "processorTimeMilliseconds": 1.12
  },
  "slowestView": {
    "view": "economicon.ui:screen",
    "cpuTimeMilliseconds": 0.41
  },
  "lateFrames": {
    "budgetMilliseconds": 14.5,
    "total": 3,
    "latestFrame": 1807,
    "latestCause": "waiting-for-the-screen",
    "latestSlowestView": {
      "view": "economicon.ui:screen",
      "cpuTimeMilliseconds": 0.38
    },
    "causes": {
      "the-engines-own-work": 0,
      "waiting-for-the-screen": 2,
      "a-collection-by-the-runtime": 1,
      "no-processor-for-the-thread": 0,
      "not-explained": 0
    }
  }
}
```

The frame shown is not itself late: it waited 5.81 ms for the window's next image, which is a frame keeping
the screen's pace, and its own work came to a little over a millisecond. Three frames of the run before it
were late, and the latest of them, frame 1807, was a frame the screen held back - in which the interface's
own view drew longest, at 0.38 ms, which is not why that frame was late.
