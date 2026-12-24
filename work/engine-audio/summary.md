# Sound and music

## For the owner
**What changed for you:**
- Sounds and music play from packs, and a mod can replace them
- Separate volumes for music and effects, changeable while playing
- The game keeps running on a PC with no sound device

**Before you merge:**
- Run the sample with sound and press space: a chime should ring over the music
- One sound test can fail when your PC is busy; it is the second time and needs a proper fix
- Nobody ran your trade game's own check here; what it shares with the engine barely changed

## Details

### What was built

`Economicon.Audio`, a presentation-tier project with its own declared public API, holds the mixer, the voices,
the bus tree, the WAV and Ogg readers, the streaming music tracks and the SDL3 device. Sounds, music and
volume buses are def types loaded as pack content under the same override and patch rules as everything else,
so a data-only mod replaces a sound, adds one of its own and turns a bus down without code. The mix is
rendered into a caller's buffer on the caller's thread, which is what lets every test assert the samples with
no device anywhere near it; the device only copies a block the frame already mixed (A9). The simulation never
sees any of it: sounds are played from presentation code in answer to published sim events, a run with sound
and one without give the same state hash, and no headless or simulation project may reference the audio
project (`PresentationArchitectureTests`).

**How to see it working**

- Hear it: `dotnet run --project samples/SampleScene.Run -- --window --sound`, then press space for the
  chime over the looping track. `--variant modded` is the same run with a mod pack that replaces the chime,
  adds a second sound and patches the effects bus to a quarter volume, so the effect is quieter and the music
  is not.
- Read it: `dotnet run --project src/Economicon.Cli -- audio packs/economicon.audio samples/SampleSoundPack`
  `samples/SampleSoundModPack --play sample.sound:chime --music sample.sound:theme --device dummy`
  `--render 48000 --json` prints every voice with its sound, bus, volume, pitch and looping, every bus with
  its volume and mute, everything refused with its reason, and the device's blocks, frames and underruns.
- Validate it: `dotnet run --project src/Economicon.Cli -- content validate packs/economicon.audio`
  `samples/SampleSoundPack samples/SampleSoundModPack` reads and decodes every sound file and opens every
  track, and reports a missing file, an unreadable format, an unknown bus and a duplicate ID with pack, file
  and line, all in one run.
- Time it: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:sound-frame`.

### The adversary's verdict

**Round 1** (over `cd663767`): FIX FIRST, four findings, each taken as a task and each now passing - coming
back to a track still fading out left nothing playing (T11), all four sound faults were not reported in one
run (T12), a music-only pack with no bus def validated clean and then played nothing (T13), and the rate
conversion every one of this goal's own files goes through had no test on its samples (T14). No finding was
disagreed with, and there are no disagreements on record for this goal.

**Round 2** (over `0a48ba04`): **SHIP**. All four fixes confirmed present, each reproducing round 1's own
demonstration, and each held by a test that goes red when the fix alone is reverted (the proofs are in
progress.md). No suppression, skipped test, loosened budget, re-recorded baseline or process-file edit in
`cd663767..HEAD`.

### Assumptions, any of which you can reverse

- **A1** (T2): a sound def states its volume, pitch and looping every time rather than inheriting them, so
  what a pack says is what plays.
- **A2** (T4): the def types for sound live with the code that loads them, not inside the audio project.
- **A3** (T4): sound and bus content load as one check with buses first, so a sound can be told its bus is
  unknown.
- **A4** (T12): a sound named twice is reported beside every other sound fault of the same run (T12 replaced
  the earlier form of this assumption, which had the duplicate reported alone).
- **A5** (T4): what is playing is reachable from `econ` now; the control API half arrived with T7.
- **A6** (T5, *Owner review*): music and long sounds are Ogg Vorbis, read by NVorbis 0.10.5 (MIT, so
  AGPL-compatible), chosen above all because a mod author can produce the format with free tools.
- **A7** (T6): music is its own kind of pack entry rather than a very long sound.
- **A8** (T6): a decoder that cannot keep up is reported where every other sound fault is reported.
- **A9** (T7, *Owner review*): the frame thread mixes and the device only copies the block, which is what the
  performance budget is written against.
- **A10** (T8): the two reading verbs do load sound, because reading content is their job.
- **A11** (T8): the sound bench measures one block of mixing with no device open.

No question is parked: there is nothing here waiting on you.

### Decisions on record (progress.md has each in full)

- T1: the engine owns its mixer in `Economicon.Audio`, producing samples for whoever asks, rather than an
  `IAudio` in the platform layer - the dependency rule and what a mod sees decided it.
- T1: the mixer works in 48 kHz stereo 32-bit float, summing past full scale held at full scale.
- T2: the sound def's fields, their defaults and the pack-relative path shape; the WAVE forms the engine reads
  and why the boundary falls there.
- T2: past the voice limit the voice started longest ago gives way.
- T2: a fade follows the quarter cosine, measured in whole frames, so a cross-fade holds its power steady.
- T3: one bus tree with one root, a bus naming the bus it feeds, gains multiplied and mute inherited, with a
  depth limit and refusals for a cycle or an unknown parent; a sound naming no bus plays on effects.
- T5: Ogg Vorbis by NVorbis 0.10.5 (A6), with the licence, the AOT publish, both ARM64 CI machines and what a
  mod author can produce weighed; a pack hands a track to the decoder by `OpenRead`.
- T5: how long a sound the engine keeps whole in memory, and where streaming takes over.
- T6: an eight-block ring decoded ahead on a thread per track; a looping track goes back by decoding again
  from the first byte, the only way that gives the file's own samples at the seam.
- T7: the frame thread mixes and the device copies (A9); how a test is held to SDL's dummy driver.
- T8: the sound bench measures one block with no device, as `engine:sound-frame` (A11).
- T9: the sample's sound defs live in two packs of their own.
- T11: what shape a track comes back in when a caller returns to it while it is still fading out.
- T12: what a later check stage may assume of a def set whose reading faulted.

### Notes for review from the check, with their reasons

- `quality/Packages.props`: adds `NVorbis` 0.10.5, the Ogg decoder A6 adopted (MIT).
- `tests/Economicon.Cli.Tests/InfoCommandTests.cs` and `tests/Economicon.Quality.Tests/EconProcessTests.cs`:
  the guard reads the expected `econ info` JSON as "skips or retries a test"; both lines only add
  `Economicon.Audio` to the assembly list the verb prints.
- `.github/ci.yml` and the four `.slnf` gate solutions: the new project joins the gate on every machine.
- Seven `PublicAPI.*.txt` files: the audio project's declared API, and the lines the host, platform, content,
  sample and test mod gained for it.
- `tests/Economicon.Quality.Tests/SampleSceneContentTests.cs`: the sample's own pack list and modded pack
  count grew because T9 gave the sample two sound packs and one sound mod pack; the test still asserts the
  exact order and the exact totals.
- Two tests were replaced by strictly stronger ones, both proved to still catch the original mutation: the
  starved-decoder allocation test (its setup was timing-dependent and failed on a busy PC) and the resampling
  start-frame test (a subset of T14's new line tests).

### Still open

- **T10, the timings on this PC, is the one task not passing**, parked from the day the goal was planned with
  "waits on a quiet window the orchestrator arranges". goal.md's *Performance* section allows the goal to
  merge without it. What it needs: a Release run of
  `dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:sound-frame` on an idle
  PC at a median of at most 0.1 ms per frame and exactly 0 bytes per frame for 64 sounds and one music track,
  then ten minutes of the same load with 0 underruns read from the starvation count in the JSON view, then
  the scenario's first baseline for this PC committed. The last bench run under load read a median of
  94,100 ns with 0 bytes and 0 hitches, about 6% inside the budget, and the cost is exactly linear in voices.
- `tradegame-game`'s check has not been run: it lives in another checkout an agent may not write to. The only
  engine file it imports that this goal changes is `quality/Packages.props`, which gains one package entry it
  does not use; `Economicon.Core` is untouched.
- **One sound test is not yet reliable on a busy PC, and this is its second failure.**
  `MixerAllocationTests.Render_WhileAMusicTracksDecoderIsBehind_AllocatesNothing` failed the fast check once
  in this session (`RED in 587.6s`, other programs using 71% of the PC) at the wait that holds the decoder
  before the measurement, and had already failed once in the session before, whose fix was this goal's own
  work. It then passed 12 runs alone, three whole-suite runs and both full checks, so it did not reproduce
  outside a full gate run. A review session may not build (finish-goal, step 4), so what was done here is to
  make the failure diagnosable - the assertion now reports frames ahead, whether a read is parked, whether the
  track ended, its fault and the starvation count - and to leave the fix to you rather than paper over it.
  Nothing was loosened. It bears on the gate, not on what the sound does: every other audio test, and this
  one on an idle PC, hold the behavior.
- The full check on all three systems is the pull request's own CI.

### Follow-ups (none blocking)

- `Fade.BackUp` climbs back over the square of the fraction the fade had fallen through, not over the time it
  fell, because the length is cut once in `BackUp` and again in `Start`; gain stays continuous and the voice
  reaches its own volume, so T11's fix functions. `BackUp() => In(_frames)` would match the logged intent, and
  wants its own test.
- The Ogg decoder allocates about 132 KB per second of decoded sound on its own thread (the frame thread stays
  at 0); NVorbis 1.0.0 cuts it to about a third.
- `PackMusic.Load` opens every music def at load, each with a thread and a 256 KB ring, played or not. Fine at
  this size; a large soundtrack wants opening deferred to first play.
- A music track inside a zip pack is held whole as compressed bytes, so "not decoded whole into memory" holds
  literally only for folder packs; zip streaming is the open item.
- `econ audio --music <id> --render N` with no `--device` always reports total starvation, because the mix runs
  far faster than real time. The verb's help should say so.
- A second content load with voices playing needs them stopped first and nothing enforces it; a stale `Bus`
  handle answers full volume. Nothing in the repo reaches it.
- A silent run of the sample never hands `SceneSounds.Load` to the content load, so a broken sound file in the
  sample's own packs is caught only in a run with `--sound`.
- `Streaming.AddTo` can answer "still playing" for one extra block and count one spurious starvation when a
  fade runs out in the block the decoder runs dry in. The counts only.
- Two slow tests outside this goal read a machine fact across a window in which it can change (`econ info`'s
  job-thread count, the save allocation window); each failed once here and passed alone. Both predate the goal.
- A real regression in either starvation test costs the gate about nine minutes, because each spins out its
  decoding patience before failing.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this PC: **GREEN in 1,314.1s** (build 99.3s, tests (all)
1,194.0s, guard scan 20.6s). The local full run is there because the goal changed `src/Economicon.Host`, and
the drawing tests it exists for passed. The fast check is **GREEN in 132.5s** on the branch as it stands,
after the one red run described under *Still open*.
