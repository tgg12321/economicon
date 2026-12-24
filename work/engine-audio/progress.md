# Progress: engine-audio

## Orchestrator note (2026-12-23): how to work here
- Nothing here waits on another goal. Other goals are changing `src/Economicon.Host` and `src/Economicon.UI` right now, so
  keep the change to the host small and in files of its own.
- **Never open the real sound device in a test or a check:** the owner uses this PC. Use SDL's dummy driver or render to
  memory. The sample makes sound only when its own switch asks for it, and only the owner runs that.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- A new package (a decoder) needs an AGPL-compatible licence and an "Owner review:" entry with the evidence.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges".
- Deleting files: only what you made, by absolute path, after listing it.

## 2026-12-23: Planned 10 tasks

Read goal.md, CLAUDE.md, `docs/agents/workflow.md`, design sections 3, 10 and 11, and the code the goal touches:
`src/Economicon.Render/PackArt.cs` and `ArtFile.cs` (how a pack's binary content is found over the load order),
`src/Economicon.Platform/Economicon.Platform.csproj` (SDL3 lives here; `Economicon.Render` reaches its device
through `InternalsVisibleTo`), `src/Economicon.Host/GameHost.cs` and `GameHost.Events.cs` (the frame, and
`OutboundEvents` as presentation's only path to published sim events), `src/Economicon.Cli/ContentCommand.cs`
(`econ content validate` and its fault reporting), `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`
and `PresentationAssembly.cs` (the presentation project list a new project must join), and
`tests/Economicon.Cli.WithoutSdl.Tests/WithoutSdlTests.cs` (the pattern for proving an assembly is not loaded).

**Ten tasks, not eight.** goal.md has ten *Done when* items, and three of them are each a slice of their own that
no other task can carry: streaming a compressed track (T5, T6), the device and its absence (T7), and the mod and
sample proofs (T9). goal.md also requires the owner's-PC timings as a held last task (T10), which is small but
cannot be folded into T8. The remaining items pair up: the JSON view and `econ content validate` share the
visibility task (T4), and the state hash, the headless proof and the allocation budget share T8.

**Risks planned early.** The decoder is the goal's named risk (ARM64, NativeAOT): T5 is its own task, with the
decision record as its first criterion and the publish and ARM64 proofs as its last, so a decoder that cannot
ship is found before T6 builds streaming on it. ARM64 needs no new machine: CI already runs `ubuntu-24.04-arm`
and `macos-latest`, both ARM64 (`.github/ci-machines.ps1`). The "never open the owner's device" risk is T7's
first criterion, with a test that fails if the hold on the dummy driver is removed; every task before T7 renders
the mix to memory and opens nothing.

**Files outside `src/` and `tests/` the plan expects an agent to change, each with a one-line reason when it
happens:** `Economicon.slnx` and `.github/*.slnf` plus the presentation list in `PresentationArchitectureTests`
(T1), `quality/Packages.props` and the shipped-package tests if a decoder package is adopted (T5), the CI or gate
files that set the audio driver for the device tests (T7), and `PublicAPI.Unshipped.txt` wherever public API is
declared. No process file is needed by any task.

**Routine choices taken while planning** (one line each, per *Decide with evidence*): a pack's sound files are
found through the layered lookup under a path carrying the ID's own pack, because that is exactly what `PackArt`
already does for textures and it gives mods the same override rule for free; the host's part of playing sounds
goes in files of its own in `Economicon.Host`, because other goals are changing that project right now
(orchestrator note above).

## 2026-12-24, T1: a mix rendered to memory, with no device anywhere near it

`src/Economicon.Audio` exists with one type: `Mixer`, which sums the sounds playing into a caller's buffer on
the caller's own thread. Nothing in it opens, names or needs an audio device; the device arrives in T7 as one
more caller of `Render`.

### Decision: where the device sits, and what produces a mix (T1, 2026-12-24)

**Question:** should `Economicon.Audio` reach SDL3 through `Economicon.Platform`'s internals the way
`Economicon.Render` reaches the GPU device, or should `Economicon.Platform` carry an `IAudio` with the mixer
above it?

**Options:**
- **Audio reaches SDL through Platform's internals, and the mixer is ours and device-free** (chosen). The
  dependency rule (design section 3) puts `Economicon.Platform`, `Economicon.Render`, `Economicon.UI` and
  `Economicon.Audio` in the same presentation row, and `Economicon.Render` already reaches sideways into
  Platform for the GPU device: `App.Device` is `internal` with `InternalsVisibleTo Economicon.Render` in the
  project file (src/Economicon.Platform/App.cs:123, src/Economicon.Platform/Economicon.Platform.csproj),
  because no SDL type may appear in a public signature. Audio gets the same treatment in T7. A game and a mod
  see engine types only, which is what design sections 10 and 11 and goal.md's "SDL3 audio behind the engine's
  own interface" ask for. A test needs no stand-in at all: `Render(Span<float>)` writes into the caller's
  buffer, so the test suite is simply another caller and asserts real samples rather than calls on a fake.
- **An `IAudio` in `Economicon.Platform` with the mixer above it.** The design doc's wording for this project
  is "SDL3 audio behind `IAudio`" (design section 10). It buys a seam a test could stand in for, but the
  mixer needs no seam, because what it produces is a buffer a test can read; the interface would have exactly
  one implementation, which the code-quality rule bans ("No interface, abstract base, factory or wrapper
  unless there are already two real implementations"), and a fake device would prove less than the real mix.
  Nothing is given up by leaving it out: an interface can be extracted later without changing a caller of the
  mixer.
- **No mixer of ours: one SDL audio stream per sound, letting SDL mix.** SDL3 does mix for you - "When the
  device needs more data, it will pull it from all bound streams and mix them together for playback"
  (CategoryAudio) - and `SDL_SetAudioStreamGain` gives each stream its own volume. Rejected: `SDL_MixAudio`'s
  own page says "Do not use this function for mixing together more than two streams of sample data", because
  it has no wider accumulator, and the goal's budget is 64 sounds and a music track; it puts the voice limit,
  the fades and the cross-fade inside SDL where nothing of ours can read them (visibility rule); and it gives
  no way at all to render a mix to memory with no device, which the goal asks for twice ("A test renders the
  mix to memory and checks the samples", "Tests on the owner's PC must be silent"). miniaudio, which does
  build its own mixing graph over a device layer, keeps the two apart for the same reason: its build-option
  table describes `MA_NO_DEVICE_IO` as "Disables playback and recording... This is useful if you only want to
  use miniaudio's data conversion and/or decoding APIs", and its engine (the voice layer) takes a device-less
  mode whose mixed frames are read with `ma_engine_read_pcm_frames()` for "offline processing or ... a
  different audio system for playback such as SDL". (That last point is from a model summary of the manual's
  engine section, not its verbatim text: the page was truncated at 40,000 of 171,000 characters. The
  `MA_NO_DEVICE_IO` line is verbatim.)

**Sources** (opened this session): https://wiki.libsdl.org/SDL3/CategoryAudio,
https://wiki.libsdl.org/SDL3/SDL_MixAudio, https://wiki.libsdl.org/SDL3/SDL_SetAudioStreamGain,
https://wiki.libsdl.org/SDL3/SDL_OpenAudioDeviceStream, https://wiki.libsdl.org/SDL3/SDL_AudioSpec,
https://wiki.libsdl.org/SDL3/SDL_AudioFormat, https://miniaud.io/docs/manual/index.html; in the repo,
src/Economicon.Platform/App.cs:123 and src/Economicon.Render/Economicon.Render.csproj for how the GPU device
is reached, design sections 3, 5, 10 and 11. (SDL_mixer's wiki pages were tried as further prior art and
answered HTTP 500.)

**Chosen:** our own mixer in `Economicon.Audio`, producing samples for whoever asks, with the device to be
reached through `Economicon.Platform`'s internals in T7. It is also the cheaper option to reverse: adding an
interface later is a refactor inside presentation, while taking 64 SDL streams back out of the design is not.

### The format the mixer works in (T1, 2026-12-24)

32-bit float samples, 48,000 frames per second, 2 channels, interleaved left then right
(`Mixer.SampleRate`, `Mixer.Channels`).

- **Float**, because summing voices in float cannot wrap: a sum past full scale is held at 1.0, which is what
  the mixer does, where a 16-bit integer sum wraps into a crack of noise. SDL takes float samples natively
  (`SDL_AUDIO_F32`, "32-bit floating point samples" in the system's byte order, SDL_AudioFormat), so the
  device needs no conversion of ours, and design section 5 allows floating point throughout presentation
  (tier P: "none needed").
- **48 kHz**, the rate desktop systems mix at and the rate the engine's own content will be authored at. A
  device that wants another rate is SDL's problem, not ours: an `SDL_AudioStream` converts between the format
  the app puts in and the format the device takes (CategoryAudio). So being wrong here costs one constant and
  a conversion, which T7 measures on the real device.
- **2 channels**, because music and the sample's sounds are stereo and 3D positioning is out of scope
  (goal.md, *Scope*). More channels have no caller, and the mixer's loop does not care how many there are.

### What was built, and the evidence

- `src/Economicon.Audio/Mixer.cs`: `Play(ReadOnlyMemory<float>)` takes a voice (false when every voice is
  taken, so a refused sound is never a silent overwrite), `Render(Span<float>)` clears the buffer, adds every
  voice into it, drops voices that have played out, and holds the sum at full scale. A played-out voice gives
  its slot to the last one, so the voices in play stay at the front of the array and `Render` touches no empty
  slots.
- Tests (tests/Economicon.Audio.Tests): `Render_WithOneSoundPlaying_GivesThatSoundsSamples`,
  `Render_PastTheEndOfASound_GivesSilence`, `Render_AcrossTwoCalls_CarriesOnWhereTheFirstLeftOff`,
  `Render_WithSeveralSoundsPlaying_SumsThem`, `Render_WithASumPastFullScale_HoldsAtFullScale`,
  `Play_WithEveryVoiceTaken_IsRefused`, `Play_AfterASoundHasPlayedOut_TakesTheVoiceItLeft`, and
  `Render_IntoAWarmedBufferWithEveryVoicePlaying_AllocatesNothing` (65 voices - the goal's 64 sounds and one
  music track - 512-frame blocks, 20 warm-up and 500 measured: 0 bytes on the calling thread, with every
  voice still playing at the end so the measured blocks really mixed 65).
- `Economicon.Audio` is listed in `Economicon.slnx`, in all four `.github/*.slnf` gate filters and in
  `PresentationArchitectureTests.PresentationProjects`, so the presentation rules now hold for it: no headless
  or simulation project reaches it, it carries no tier stamp, no SDL or other adopted type is in its declared
  public API, and it keeps no statics of its own.
- Fast gate: `GREEN in 213.1s` (build, fast tests, guard scan).
- **Looked at it, not only at the tests:** a throwaway test mixed a 440 Hz and a 660 Hz sine at 0.6 each for
  480 frames and printed the result: the mix rises 0, 0.086, 0.172, 0.257, 0.340, 0.422 ... in both channels,
  peaks at exactly 1.000 with 138 samples held at full scale (0.6 + 0.6 would be 1.2), and both voices leave
  when their sound ends. The file was deleted after the look; the CLI and the JSON view of what is playing
  arrive in T4, which is where this becomes something an agent can read without a test.

**Notes for review, with their reasons:** the four `.github/*.slnf` gate filters list the new project, and the
test project in the two filters that run tests on Linux and macOS, because `GateSolutionTests` requires every
project of the solution to be in the macOS filter and in exactly one of the three split filters;
`src/Economicon.Audio/PublicAPI.{Shipped,Unshipped}.txt` are the new project's declared public API, which the
build requires for every public member.

**Follow-up noticed:** `Mixer.Playing` is the only thing a caller can read about the mix today; T4 gives it
the JSON view the visibility rule asks for.
