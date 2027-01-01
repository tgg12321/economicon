# Drawing base: three branches joined and reviewed, 2026-12-31

Joins mesh buffer reuse, bright scenes and the shader compiler's notes. Measured on a Ryzen 9 9950X3D with an RTX 3090
and its built-in Radeon graphics, Windows, Direct3D 12, SDL 3.5.0 (`ea7a2da`), Release. No Intel card was measured.

## Long waits for a frame in flight: the watcher was late, not the card

A reference thread with a core of its own polled each fence, while the renderer shared 2 or 4 cores with busy threads.
Frames of 2560x1440 at 180 a second, up to 900 a run, one run each. Longest times in milliseconds:

| Card, busy threads on cores | Card itself | Watcher after the card | Wait for a slot, before | Wait for a slot, after |
|---|---|---|---|---|
| RTX 3090, 0 on 2 | 33.5 | 32.2 | 30.7 | 0.0 |
| RTX 3090, 2 on 2 | 38.9 | 69.4 | 55.7 | 3.4 |
| RTX 3090, 4 on 2 | 39.1 | 69.9 | 71.4 | 2.5 |
| RTX 3090, 4 on 4 | 9.4 | 142.8 | 142.7 | 2.5 |
| RTX 3090, 8 on 4 | 4.2 | 31.5 | 2.0 | 2.0 |
| Built-in Radeon, 4 on 2 | 18.8 | 95.2 | 103.3 | 24.5 |

The first two columns of times are from the runs before the change. In all six runs before it, the worst wait
was nearly all watcher. The watcher spins, so Windows takes its core away at the end of each turn and never gives it
the boost a woken thread gets.

**Choice.** The frame thread waits on the fence itself when it has to wait, and whichever thread sees a frame finished
first stamps it. Against: a higher priority for the watcher (it spins, so it would take a whole core from the game),
and a blocking watcher (SDL's Direct3D 12 wait holds the submit lock, so it would stall the next submission).
[SDL's source](https://raw.githubusercontent.com/libsdl-org/SDL/release-3.4.0/src/gpu/d3d12/SDL_gpu_d3d12.c) shows the
lock. The 670 ms seen on the Intel laptop was not reproduced here; the mechanism fits it, the number is unproven.

The watcher still spins for a whole core, and its late stamps still lengthen *measured* frame times on a busy PC.

## A lost device

SDL compares a fence with the value 1, and every fence of a removed Direct3D 12 device reads as the largest number, so
none ever finishes. Waiting for one never ended. With `ID3D12Device5::RemoveDevice` called on the real device, the next
frame that drew a mesh crashed the process inside `SDL_PushGPUFragmentUniformData`. Now the next frame throws a
`PlatformException` that says the device was lost, and shutdown took 2 ms. A device lost in the moment between the check
and the recording can still crash inside SDL. The engine does not make a new device by itself.

## Mesh buffers

- A submission can fail after the card was given the work (SDL reports a failed present that way). The buffers that
  frame drew could be used again while it ran. They now wait for the next frame's fence.
- A test runs 12 seeds of 120 random steps of replace, draw, cancel, fail and drain, and another has four threads
  taking handles while the frame thread returns them. Beyond the failed submission neither found a fault.
- Cost that stays: a mesh's buffers round up to a power of two, so a mesh that is never replaced can hold up to twice
  its size, about 1.4 times on average over evenly spread sizes. Exact first buffers would avoid it, and would bring
  back one release, with its slow submission, for every mesh replaced for the first time.

## Bright scenes

- **Off.** 25 pictures of ordinary scenes are byte for byte those of `origin/main`.
- **First frame.** The time goes to eleven pipelines and, at each new size, the pictures. One bright frame asked for on
  a loading screen, with nothing in its scene, makes both: the next one recorded in 0.2 ms on the RTX 3090 and 0.4 to
  0.7 ms on the built-in card, where the first took 10 to 91 ms. The old advice, a small offscreen target, left the
  pictures to be made in play and cannot be followed from a hosted view. The guide now says this.
- **Bloom format.** R11G11B10F rounds down in every pass: beside an orange lamp, 5% of the red and 9% of the blue were
  gone, and a white lamp's glow was up to 10 of 255 off white. Half floats cost the same within the noise, 1.1 ms in
  all at 1600x900 and 2.6 to 2.8 at 2560x1440 on the built-in card, 0.06 and 0.11 on the RTX 3090.
- **Steps over black.** Noise of under half an 8-bit step is added where bloom is. Exact colours stay exact.
- A view one pixel wide could show its neighbour's glow, and a strength near the largest float showed black. Both mended.
- Sizes, two views and colours near white held up as claimed. White itself shows as 242 of 255, as documented.

On the card: the noise and the blur, both presentation only. One seed still gives one world.

## Notes for review

- `SceneColour_WithoutTheSmallFormat_BloomsInTheScenesOwn` is removed with the small format it chose between.
- `BrightShow.frag` was recompiled with the tool named in `docs/shader-compiler.md`; no other compiled form changed.
- `PublicAPI.Unshipped.txt` changes only as the bright-scene branch declared it; the review added no public member.
- The 18 interface pictures the mesh-buffers branch had redrawn on a laptop, 1 of 255 different, are `main`'s again.

`scripts/check.ps1 -Full`, run once with nothing else of this work running: green in 1,487 s, no time limit failed.
