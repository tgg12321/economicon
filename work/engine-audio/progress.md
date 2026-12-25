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

## 2026-12-24, T2: a pack's sound plays by ID, with volume, pitch, looping, stop and fade

`Economicon.Audio` now reaches content. `SoundDef` is a def type; `PackSounds` binds it, finds each sound's
file over the load order and decodes it, and plays it by ID through one `Mixer`; `Wav` reads the WAVE forms
the engine accepts; and a voice now carries a handle, a volume, a pitch, looping, a stop and a fade.

### The sound def: its fields and the path shape

`engine:sound` (`PackSounds.DefType`), bound to `SoundDef`:

| Field | Holds | Range |
|-------|-------|-------|
| `file` | the sound's file name, with its extension, inside its own pack's audio folder | a file name, no folders, ending `.wav` |
| `volume` | how loud it plays | 0 to 1 |
| `pitch` | how fast it plays against its own recording | 0.25 to 4 |
| `loops` | whether it repeats until stopped | true or false |

**There are no defaults: every field is required.** A def file in this engine holds no optional number, so
each is written out; the reasoning and what it would take to change is questions.md, A1. A pack that wants
defaults writes one def with the plain values and gives the rest a `parent`.

**Path shape:** `audio/` then the ID's own pack, then the def's `file`, which is exactly what `PackArt` does
for a texture (`art/`, the pack, the name, `.png`; src/Economicon.Render/PackArt.cs:49). The ID's own pack is
in the path, so a later pack replaces a base pack's sound by shipping a file at the same path and two packs'
sounds of the same name never collide.
`PackSoundTests.Play_ForASoundALaterPackShipsTheSameFilePathFor_PlaysTheLaterPacksFile` loads `base` then
`mod` and hears the mod's samples under the base pack's ID.

`file` is a file name and not a path on purpose: a def that reached out of its own pack's folder with a
folder separator or a parent reference would break the override rule the whole lookup rests on, so that is a
fault naming the name and why.

### The WAVE forms the engine reads, and why the boundary falls there

Read: a RIFF WAVE file, little-endian, whose `fmt ` chunk is 16-bit PCM (format 1) or 32-bit float
(format 3) - or extensible (format 0xFFFE) whose SubFormat begins with either - in 1 or 2 channels, at 8,000
to 192,000 frames a second. Unknown chunks between `fmt ` and `data` are skipped, and a chunk's odd length is
padded to the next even byte. A mono file's one channel goes to both of the mixer's, so it is heard in the
middle. 16-bit samples are divided by 32,768, which puts -32768 exactly at -1 and 32767 a step short of 1.

- **Why those two formats.** They are the two uncompressed ones RIFF defines, and the only ones a recording
  tool writes by default; A-law and mu-law (formats 6 and 7) are telephone codecs, and the compressed format
  this goal wants arrives in T5 as its own reader, not as a WAVE payload.
- **Why 16-bit and 32-bit only.** 8-bit PCM is stored as offset binary rather than two's complement, a second
  rule for a depth no game ships, and 24-bit is three bytes in a four-byte container with its own valid-bits
  field. Both are refused by name, and the message says what is read, so a pack author knows what to export.
  This is the boundary the *Keep the goal the size it was approved at* rule asks for rather than
  completeness: the inputs here cannot all be listed, so the engine handles what content is authored as and
  refuses the rest with a clear message, with a test for each refusal.
- **Why any sample rate.** A voice already reads its sound at a fractional step for pitch, so a file's own
  rate folds into that same step (its rate over the mixer's, times the pitch) and costs nothing: refusing a
  44,100 Hz file would turn a modder's ordinary recording away for no gain. The range only rules out a rate
  that is far likelier to be damage than a recording.
- **Sources** (opened this session): https://www.mmsp.ece.mcgill.ca/Documents/AudioFormats/WAVE/WAVE.html for
  the chunk layout, the format codes (0x0001 PCM, 0x0003 IEEE float, 0xFFFE extensible), the pad byte
  ("Padding byte if _n_ is odd"), "PCM data is two's-complement except for resolutions of 1-8 bits, which are
  represented as offset binary", "the number of bits per sample is to be rounded up to the next multiple of 8
  bits. This rounded-up value is the container size", and that a reader must not assume a fixed 44-byte
  header; https://learn.microsoft.com/en-us/windows/win32/api/mmreg/ns-mmreg-waveformatex for "To describe a
  PCM format with more than two channels requires WAVEFORMATEXTENSIBLE" and for PCM's `wBitsPerSample`
  "should be set to either 8 or 16" against IEEE float's 32; and
  https://learn.microsoft.com/en-us/windows/win32/api/mmreg/ns-mmreg-waveformatextensible for the SubFormat
  GUID and "The cbSize member must be at least 22". (Microsoft's own RIFF overview page is a 404 and
  SDL_LoadWAV's page says nothing about which forms it reads, so neither is cited.)

The committed file the reader is held to, `tests/Economicon.Audio.Tests/sounds/steps.wav`, was written by
Python's own `wave` module, not by anything of ours: six frames whose 16-bit values include both ends of the
range, so the test proves the reader makes sense of another writer's bytes.

### Decision: which voice gives way past the voice limit (T2, 2026-12-24)

**Question:** when every voice is taken and a sound is asked for, which voice stops?

**Options:**
- **The voice that has been playing longest** (chosen). Unreal's Sound Concurrency offers exactly this as
  "Stop Oldest": "Stop the oldest playing sound", and makes it the fallback for two of its other rules -
  "Stop the lowest priority sound. If all sounds have the same priority, stop the oldest sound instead". Meta
  XR Audio does it with no choice at all: past its voice limit "the oldest voice (i.e. the one that has been
  playing the longest) is silenced" and "the channel is reused for the next voice". It needs nothing from the
  sound but its age, which is the only thing this engine knows about a voice today, and it is what a player
  expects when the same effect is spammed: the newest is heard.
- **The lowest-priority or quietest voice.** Unreal offers "Stop Lowest Priority" and "Stop Quietest"; Unity
  virtualizes "instances with the lowest priority first" and breaks ties on "the one with the lower volume".
  Rejected for now because this engine has no priority, no distance and, until T3, no bus: the only input
  either rule could use is the def's own volume, which says what the sound is, not how much it matters.
  Either becomes possible once buses exist, and neither is hard to add: it is one comparison in `Oldest()`.
- **Turn the new sound away** (what T1 did, `Play` returning false). Unreal calls it "Prevent New". Rejected
  because the task asks for a voice that gives way, and because a player hears a dropped new sound as the game
  failing to respond, where a cut-off old one is usually already past its loudest.
- **Make it virtual rather than stopping it**, the way Unity and FMOD do: keep the voice's position, stop
  mixing it, and let it come back when something frees up. Rejected as far more machinery than this goal
  needs, and goal.md puts the voice limit and which sound gives way squarely among the choices agents make.

**Sources** (opened this session):
https://dev.epicgames.com/documentation/en-us/unreal-engine/sound-concurrency-reference-guide,
https://developers.meta.com/horizon/reference/xr-audio/v74/class_meta_x_r_audio_settings,
https://docs.unity.com/en-us/engine/current/script-reference/unityengine/audiosource/priority. (FMOD's
virtual-voice pages answered HTTP 200 with an empty body and HTTP 403, and Wwise's answered 403, so what
those two do is cited only where another page states it.)

**Chosen:** the voice with the lowest number, which is the one started longest ago, gives way. Because voices
are kept at the front of the array and a freed slot takes the last one, the slots are unordered, so the
oldest is found by its number rather than by its place: a walk of at most the voice limit, allocating
nothing.

### Decision: the shape a fade-out follows (T2, 2026-12-24)

**Question:** over a fade's length, how does a voice's gain fall?

**Options:**
- **A quarter cosine, the sine of a right angle times the fraction of the fade left** (chosen). Audacity's own
  guidance names this shape for exactly this job: its "Cosine" fade "is often used for fading out music as it
  produces a smoother, more _musical_ sounding fade out than a linear fade", and a cosine curve "rises
  moderately steeply from silence and gradually levels out". It is also the equal-power curve, which is what
  T6's cross-fade needs on both sides: squared against its own mirror it sums to one, so two tracks fading
  through each other hold their loudness where a pair of linear fades dips. Audacity states that dip as the
  problem: "A common problem when crossfading two sounds using linear fade effects is that the volume level
  may drop a little midway through the transition." Choosing it now means T6's cross-fade is this same curve
  and its mirror, not a second shape.
- **Linear in amplitude.** The simplest, and Audacity describes it as "the most simple type of fade where the
  level rises or falls at a constant rate". Rejected: constant in amplitude is not constant to the ear, it is
  the shape that dips in a cross-fade, and it costs the same to compute as the cosine here.
- **Linear in decibels.** The shape that sounds most even on a long musical fade, but it never reaches
  silence, so it needs a floor and a rule for the last step - machinery for no gain over the cosine on the
  fades this engine does.

**Sources** (opened this session): https://manual.audacityteam.org/man/fade_and_crossfade.html,
https://manual.audacityteam.org/man/adjustable_fade.html.

**Chosen:** the quarter cosine, measured in whole frames. The fade's last frame is silent, so a voice that
fades out never ends on a step down from whatever it was still sounding at, and the frame after that is where
it leaves its voice. `MixerTests.FadeOut_OverAGivenTime_FallsOnTheQuarterCosineAndEndsOnSilence` asserts all
eight frames of an eight-frame fade against the curve; halfway through it is at 0.7071, where a linear fade
would be at 0.5.

### Routine choices (one line each)

- **Pitch by linear interpolation between the two frames a fractional read falls between**, over
  nearest-neighbour: nearest is audible as a rasp on any pitch that is not a whole ratio, and a windowed sinc
  is a far larger piece of work for a shift of at most two octaves; a read at step exactly 1 lands on
  fraction 0, so an unpitched sound at the mixer's own rate still gives its samples back exactly.
- **A voice's position is held as a `double` in the sound's own frames**, over fixed point: 52 bits of
  mantissa hold a ten-minute track's frames exactly, presentation may use floating point (design section 5),
  and a step of exactly 1 accumulates with no drift at all.
- **A handle is a number that is never given out twice**, over an index into the voice array: a freed slot
  takes the last voice, so an index would land on whatever moved into it, where a stale number simply names
  nothing and the call is refused.
- **A file the engine cannot play is reported as `FileUnreadable`**, over a new error kind: it is the
  loader's own generic kind for exactly this (src/Economicon.Content/ContentPack.cs:109), and adding a kind
  would change a simulation-tier enum for nothing a reader of the fault would notice.
- **The sound def's own volume and pitch are checked at load against the same bounds the mixer's public API
  throws on**, so a pack and a code mod are refused the same values in the same range.
- **A fade's length is rounded to whole frames, not truncated**, so a fade of all but a hair of a frame is
  that frame rather than none of it.

### What was built, and the evidence

- `src/Economicon.Audio/Wav.cs` and `WavRead.cs`: the WAVE reader and what it gives back - a sound or the
  reason, never both, and the reason is a sentence about the file alone that the caller puts a pack and a
  path on.
- `src/Economicon.Audio/Sound.cs`: samples plus the rate they were recorded at, which travel together.
- `src/Economicon.Audio/Voice.cs`: the handle. `default` is no voice at all.
- `src/Economicon.Audio/SoundDef.cs` and `PackSounds.cs`: the def and the thing that binds it, finds its file
  over the load order, decodes it at load (so `Play` never touches a file: the frame thread waits on nothing)
  and plays it by ID.
- `src/Economicon.Audio/Mixer.cs`: `Play` now takes a volume, a pitch and looping and gives back a voice,
  stealing the oldest past the limit; `SetVolume`, `SetPitch`, `Stop` and `FadeOut` act on a voice that is
  already playing; `Render` reads each voice at its own step, interpolating, wrapping a looping voice's
  overrun into the next pass so the seam is one step like every other.
- Tests (60 in tests/Economicon.Audio.Tests, all green): `WavTests` covers the committed file, mono, 32-bit
  float, extensible, a skipped chunk, and the refusals (not RIFF, empty, not WAVE, 8-bit, 24-bit, format 6,
  0 and 3 channels, three sample rates, a cut-short data chunk, no data chunk, a part frame);
  `MixerTests.Play_PastTheVoiceLimit_StopsTheVoiceThatHasBeenPlayingLongest`,
  `Play_OfTheSameSoundTwice_GivesTwoVoicesThatBothSound`,
  `Render_AcrossALoopingVoicesSeam_CarriesTheWaveformOnWithNoGapAndNoStep`,
  `FadeOut_OverAGivenTime_FallsOnTheQuarterCosineAndEndsOnSilence`,
  `Stop_OnAPlayingVoice_TakesItOutOfTheVerySamplesRenderedNext`,
  `Stop_OnAVoiceThatHasAlreadyEnded_IsRefusedRatherThanLandingOnAnother`;
  `PackSoundTests` covers the pack path, a later pack's replacement winning, the def's volume, pitch and
  looping reaching the mix, an unknown ID being silence, and five kinds of fault;
  `MixerAllocationTests.StartingChangingAndEndingAVoice_OnAMixerFullOfThem_AllocatesNothing` holds
  `Play`, `SetVolume`, `SetPitch`, `FadeOut` and `Stop` to 0 bytes on a mixer at its voice limit.

**Notes for review, with their reasons:** `src/Economicon.Audio/PublicAPI.Unshipped.txt` is the project's
declared public API, which the build requires for every public member (`Mixer.Play` changed shape and the
sound, voice and def types are new); `tests/Economicon.Audio.Tests/Economicon.Audio.Tests.csproj` gains a
reference to `Economicon.Sim` because a sound def is registered and loaded through a module and the content
loader, exactly as a game or a mod would; `MixerTests.Play_WithEveryVoiceTaken_IsRefused` was rewritten as
`Play_PastTheVoiceLimit_StopsTheVoiceThatHasBeenPlayingLongest` because this task changes that behaviour
(T1 turned the new sound away; T2 gives way), and `MixerTests` and `MixerAllocationTests` were rewritten for
`Play`'s new shape.

**Follow-ups noticed:**
- A def file holds no optional number (questions.md, A1). Teaching `DefFieldType` to unwrap `Nullable<T>`
  would let every def type have defaults, but it is a change to the content project with its own questions.
- `PackSounds.Load` decodes every sound into memory, which is right for effects and wrong for a long music
  track; T6's streaming is where that splits.
- One mixer belongs to one thread. T7, which gives the device a thread of its own, is where the handover
  between the frame thread and the device's belongs.

## 2026-12-24 — T3: volume buses as defs that change what is already playing

### Decision: the shape of the bus tree, and how a bus names its place in it (T3, 2026-12-24)

**Question:** how are buses arranged, how does a bus's volume combine with the one above it, and does a bus
name its parent or its children?

**Options:**
- **One tree with a single root, each bus naming the bus it feeds, gains multiplied down the chain, mute as a
  gain of nothing that everything under it inherits** (chosen). Pindrop, Google's game audio library, is the
  closest prior art with buses in data files: "A bus data file must be supplied by the user which contains a
  list of Bus defintions and how they are related", "There is always a single `master` bus. This is the root
  bus from which all other buses descend", "all changes to that bus's gain level affect all children of that
  bus as well", and "All SoundCollectionDefs define which bus they are to be played on" - a tree with one
  root, defined in data, with a sound naming its bus, which is exactly the shape this task asks for. Unity's
  mixer is the same tree built in a tool ("Right-click on an existing AudioGroup ... and select **Add child
  group** or **Add sibling group**", "This parents the target AudioGroup above the one selected") with a mute
  per group ("**Mute** - This toggle includes the current AudioGroup in the audible mix or excludes it from
  being heard in the global mix"). Neither page states whether gains multiply or whether a muted parent
  silences its children, so the rule here is the engine's own, written down and tested: a bus plays at its
  own volume times the gain of the bus it feeds, and a muted bus plays at nothing, which leaves everything
  under it at nothing too. Multiplying is what makes a master volume mean what a player expects - halving it
  halves everything - and makes mute and a volume of zero the same thing, which is what FMOD's Studio docs
  say of theirs.
- **A bus naming its children instead**, as Pindrop's `child_buses` does. Rejected on moddability: a mod
  adding one bus would have to patch the list on the bus above it, where naming the bus it feeds means a mod
  adds a def and nothing else changes. The same shape either way; only who writes the edge differs.
- **A left-to-right chain rather than a tree**, which is Godot's: "Routing always passes audio from buses on
  the right to buses further to the left. This avoids infinite routing loops." Rejected because the order a
  pack's defs happen to load in is no place to hang a routing rule, and a mod inserting a bus would shift
  everything after it. Godot gets cycle-freedom for nothing this way; a tree has to refuse a cycle itself,
  which is one of the refusals below.
- **A gain per bus with no tree at all** (a flat list of named volumes). Rejected: a player's master volume
  would then have to be applied by every caller, and nothing would stop a mod's bus escaping it.

**Sources** (opened this session): https://google.github.io/pindrop/pindrop_guide_buses.html,
https://docs.unity.com/en-us/engine/current/manual/audio/mixer/overview,
https://docs.unity.com/en-us/engine/current/manual/audio/mixer/specifics,
https://docs.godotengine.org/en/stable/tutorials/audio/audio_buses.html. (FMOD's own mixing page answered
HTTP 200 with an empty body, twice, so what FMOD does is cited only where the search result quoted its text.)

**Chosen:** one tree, one root, a bus naming the bus it feeds, gains multiplied, mute inherited. The buses
are kept in an order where a bus always comes after the bus it feeds, so every gain is one forward pass over
an array: setting a volume or a mute allocates nothing and reaches the next block mixed.

### The tree's shape, its depth limit, and what is refused

- **Shape.** Exactly one bus feeds no other; that bus is the root and every other bus reaches it. The
  engine's own pack (`packs/economicon.audio`) ships three: `master` as the root, with `music` and `effects`
  feeding it. A mod adds buses under any of them.
- **Depth limit.** `Buses.DeepestNesting` is 8: a bus may sit at most eight buses under the root. The engine
  ships one deep, and no mixer tree in the prior art above goes past three or four, so eight is room to
  spare; the limit is there so a pack cannot write a chain whose volumes multiply down to nothing or whose
  placing pass walks for ever.
- **Refused at load, each with the pack, the file and the line** (`BusTests`): a bus feeding one no pack
  holds (`Load_WhenABusFeedsOneNoPackHoldsABusFor_FaultsNamingTheBusAndTheOneItNames`); two buses feeding
  each other (`Load_WhenTwoBusesFeedEachOther_FaultsNamingEachOfThem`); a bus feeding itself
  (`Load_WhenABusFeedsItself_FaultsNamingIt`); a bus past the depth limit
  (`Load_WhenABusIsNestedDeeperThanTheEngineAllows_FaultsNamingTheOneTooDeep`); a second bus feeding none
  (`Load_WithASecondBusThatFeedsNoOther_FaultsNamingTheBusThatAlreadyFeedsNone`); and a volume outside zero
  to one (`Load_WhenABusVolumeIsOutsideTheRangeTheMixerTakes_FaultsNamingTheBusAndTheField`). A load that
  reported any of them leaves no bus at all, so nothing plays at a gain nobody wrote
  (`Load_ThatWasRefused_LeavesNoBusForAnythingToPlayUnder`).

### The bus a sound that names none plays on

`Buses.DefaultBus` is `economicon.audio:effects`: a game's sounds are mostly effects, and music is the one a
player sets apart. A sound names its bus in its def's `bus` field, which is optional because it is a string
and so a nullable reference type the binder takes (questions.md, A1 covers why no *number* may be left out).
A load that holds no bus of that ID refuses every sound naming none, with the message naming that bus
(`Load_WithNoBusAtAllAndASoundThatNamesNone_FaultsNamingTheBusItWouldHavePlayedOn`), so a game that ships its
own buses is told exactly what to add. A voice's bus reads back from `Mixer.BusOf`, for a sound that named one
and for one that named none (`Play_ForASoundWhoseDefNamesABus_PlaysItUnderThatBus`,
`Play_ForASoundWhoseDefNamesNoBus_PlaysItUnderTheBusASoundThatNamesNonePlaysOn`).

### Routine choices (one line each)

- **`feeds` over `parent` for the bus a bus feeds**: `parent` is reserved, because it is the field every def
  inherits another's fields by (src/Economicon.Content/ReservedFieldNames.cs:21), so a bus def could not
  declare it at all; `feeds` also leaves a bus free to use def inheritance for its volume.
- **The bus a def names is plain text the audio loader resolves, over `ContentRef`**: a reference resolves
  over every def of a load with nothing saying its kind, so a bus naming a sound would resolve and the audio
  loader would have to check the kind anyway, and `def.WhereOf(field)` already gives a plain field the pack,
  file and line a fault needs.
- **Mute is not a def field**: nothing asks a pack to ship a bus already muted, and mute is a thing a player
  does at runtime. A pack that wants a bus silent ships it at volume zero.
- **Reading a bus the load never gave throws rather than answering**: unlike a voice, a bus does not end on
  its own, so a handle naming none is a mistake in the caller and not a sound that finished.

### What was built, and the evidence

- `src/Economicon.Audio/BusDef.cs`, `Bus.cs`, `Buses.cs`: the def, the handle, and the tree with its load,
  its refusals and the volume and mute a game sets and reads back.
- `packs/economicon.audio/`: the engine's own audio pack, read off disk as any mod's is. Its three buses load
  through the engine's own loader (`Load_OfTheEnginesOwnAudioPack_HoldsMasterWithMusicAndEffectsUnderIt`).
- `src/Economicon.Audio/Mixer.cs`: `Play` takes the bus a voice plays under, `BusOf` reads it back, and
  `Render` mixes each voice at its bus's gain. A muted voice is mixed at nothing and plays on all the same.
- `src/Economicon.Audio/SoundDef.cs`, `PackSounds.cs`: a sound names its bus, or plays on the default one, and
  a bus no pack holds is a fault naming the sound and the bus.
- Tests (82 in tests/Economicon.Audio.Tests, all green; the fast check GREEN in 152.9s). The samples a bus
  changes: `SetVolume_OnTheBusAVoiceIsPlayingUnder_ChangesTheSamplesRenderedNext`,
  `SetVolume_OnTheBusThatAVoicesOwnBusFeeds_ChangesTheSamplesRenderedNext`,
  `SetMuted_OnABusAVoiceIsPlayingUnder_SilencesItAndLeavesItPlayingOnWhereItGotTo` (which asserts the fifth
  and sixth frames of a ramp, so a voice that had paused or restarted while muted would fail it).
  Read-back and refusal: `SetVolumeAndSetMuted_OnABus_AreWhatTheBusReadsBackAs`,
  `SetVolume_OutsideTheRangeABusTakes_IsRefusedWithAMessageNamingTheBus`,
  `Find_ForAnIdNoPackHoldsABusFor_GivesNoBus`. Zero bytes:
  `BusAllocationTests.SettingABusesVolumeAndMute_OnTheEnginesOwnBuses_AllocatesNothing`.
- **The tests were checked against the code, not only run.** Three mutations of the implementation were run
  to prove the new tests bite: dropping the parent's gain from the product failed
  `SetVolume_OnTheBusThatAVoicesOwnBusFeeds_...` alone, and ignoring mute in the gain failed
  `SetMuted_OnABusAVoiceIsPlayingUnder_...` alone. (A third, returning full gain for every bus, the analyzers
  refused to compile, which is its own evidence.)
- **Looked at, not only tested.** `econ content validate packs/economicon.audio --json` reads the committed
  pack, places it in the load order and finds all three bus defs at their lines, and reports each as
  `unknown-def-type` because the CLI registers no audio def type yet. That registration is T4's own work
  ("report every sound fault in one validate run"), which is why nothing here wires it.

**Notes for review, with their reasons:** `src/Economicon.Audio/PublicAPI.Unshipped.txt` is the project's
declared public API, which the build requires for every public member (`Mixer.Play` changed shape again, and
the bus def, handle and tree are new).

**Follow-ups noticed:**
- Nothing registers the sound and bus def types with the engine's own host yet, so neither `econ content
  validate` nor a game sees them; T4 and T7 are where that lands.
- A second content load replaces the whole bus tree, and a voice holds its bus as a place in the load that
  started it. Nothing in the repo reloads content while sound plays; when T7 gives the device a thread, the
  handover should stop every voice before a reload.
- `Buses.DefaultBus` names a pack ID in engine code, which is the one place the engine's own audio pack is
  named outside data. A game that ships neither that pack nor a bus on every sound is told so at load.

## 2026-12-24 — T4: what is playing as JSON, and every sound fault in one validate run

The mixer now says what it is playing and what it turned away, there is a line of JSON that reads it, `econ
audio` prints that line, and `econ content validate` reports a pack's sound faults with the pack, the file
and the line.

### What was built

- **The mixer reports itself.** `Mixer.PlayingAt(at)` gives each voice in play as a `PlayingSound`: the
  voice, the sound's ID, its bus, and the volume, pitch and looping it is playing at *now* rather than the
  ones its def asked for. The sound's ID travels with its samples (`Sound.Id`), set when a def names them, so
  the call that starts a voice did not have to grow a parameter and a mixer fed raw samples still answers (no
  ID at all).
- **The mixer remembers what it refused.** `Mixer.Refusals` counts every sound a run asked for and did not
  get; `RefusalAt`, `RefusalsHeld` and `OldestRefusalHeld` read the latest `Mixer.RefusalsRemembered` (64) of
  them. Three causes (`SoundRefused`): a voice the limit turned away, a play of an ID no pack holds, and a
  sound the load could not make playable. Each carries the sound's ID and a sentence. The two a frame
  reaches carry a sentence written once (a field on the mixer, a constant on `PackSounds`), so recording one
  writes a struct into a ring and allocates nothing.
- **`AudioStateJson`** writes the whole view as one compact line: the voice limit, every voice (with
  `heardAt`, its own volume times every volume and mute above it, which is the number that answers why a
  sound cannot be heard), every bus with its volume, mute and gain, and a bounded page of the refusals with
  the total, the first shown and where the next page starts - the shape every bounded answer of this engine
  has (`ReloadsJson`). `Buses` gained `BusAt`, `IdOf` and a public `GainOf` for it to read.
- **`econ audio <pack>... [--play pack:name]... [--voices n] [--from n] [--limit n] [--json]`**: loads a pack
  set's buses and sounds through the API a game uses, plays what it was told to, and prints that view. No
  device is opened and nothing is heard. Exit codes: 0, content faults (1) when a pack is faulted and nothing
  was played, usage, engine error.
- **`econ content validate` reports sound faults.** `AudioDefsModule` joins `ModuleCatalog.OfTheEngine` and
  brings the two def types; the engine's own audio pack ships beside the binary as `economicon.ui` does; and
  `ContentCommand` hands the loader the audio content's own check beside the world-settings one.
- **One check, not two.** `PackSounds.Load` now builds the bus tree and then reads the sounds (questions.md,
  A3), so a caller cannot pass them in the wrong order and one run reports every sound's fault.
- **A missing sound file now has a place.** It used to be reported with no pack and no line, because the
  lookup that found nothing had none; it is now reported at the def's own `file` field, with the path it
  looked for in the sentence. `Load_WhenNoPackHoldsTheSoundsFile_...` was renamed and now asserts the pack,
  the file and the line.

### Decisions

Four are in questions.md as assumptions: where the def types' reader lives (A2), buses and sounds as one
check (A3), a duplicate sound ID stopping a validate run before the sound checks (A4), and the control API
half of the view waiting for T7's device (A5). A5 and A4 are the two an owner reading the list should see:
one acceptance item asked for all four faults in one run and the content loader's staging gives three, and
one asked for the control API, which cannot hold a mixer until a presentation host owns one.

Routine choices, one line each:

- **The sound's ID on `Sound` over a parameter on `Play`**: `Play` has changed shape twice already and 35
  call sites read it; an `init` property leaves every one of them compiling and says the truer thing, that a
  sound of the content knows which sound it is.
- **A ring of 64 refusals over a growing list**: a run that refuses thousands must still answer in bounded
  output and allocate nothing per frame (visibility and performance rules); the total is kept for ever.
- **`heardAt` in the view**: without it a reader sees a voice at volume 1 under a muted master and cannot
  tell why it is silent.
- **Text written off the mixer, not off the JSON**: `AnswerText` reads a paged answer whose total and from
  are at the root, and this view pages only its refusals; off the JSON it printed "0 playings (showing 1 to
  1)".
- **`Mixer.cs` split**: the guard's 400-line limit. `Mixer.Sounding.cs` holds what one voice does to the
  samples; `Mixer.cs` holds what a caller does to the mixer.

### Evidence

- The fast check: **GREEN in 226.4s** (build 40.8s, fast tests 174.4s, guard scan 11.2s).
- Audio tests: 98 in `tests/Economicon.Audio.Tests`, 16 of them new.
  - What is playing: `PlayingAt_ForASoundPlaying_GivesItsIdBusVolumePitchAndLooping`,
    `PlayingAt_AfterAVoiceWasChanged_GivesWhatItIsPlayingAtNow`, `PlayingAt_PastTheVoicesInPlay_IsRefused`.
  - What was refused: `Play_PastTheVoiceLimit_RefusesTheSoundThatGaveWay`,
    `Play_WithinTheVoiceLimit_RefusesNothing`,
    `Refusals_PastWhatTheMixerHolds_CountsThemAllAndKeepsTheLatest` (which proves the ring keeps the latest
    and the total counts past it), `RefusalAt_PastWhatIsStillHeld_IsRefused`.
  - The JSON's fields: `AudioStateJsonTests`, eight tests, one per field group -
    `Write_WithOneSoundPlaying_NamesItsSoundBusVolumePitchAndLooping`,
    `Write_WithTheBusAboveAVoiceTurnedDown_SaysWhatTheVoiceIsReallyHeardAt`,
    `Write_OfTheEnginesOwnBuses_NamesEachWithItsVolumeMuteAndGain`,
    `Write_AfterAPlayOfAnUnknownSound_SaysWhatWasAskedForAndWhy`,
    `Write_AfterAVoiceGaveWayToTheLimit_SaysSoWithTheSoundThatGaveWay`,
    `Write_AfterASoundWhoseFileCouldNotBeRead_SaysSoWithThePackAndFileInTheReason`,
    `Write_WithMoreRefusalsThanTheLimitAsked_AnswersThePageAndWhereTheNextStarts`,
    `Write_OfAMixerWithNothingLoaded_IsAnEmptyViewRatherThanNoAnswer`.
- CLI tests: `ContentValidateSoundTests` (6) and `AudioCommandTests` (8), all green, plus four new rows in
  `EveryExitCodeTests` that run every code `econ audio` declares for real.
  `ContentValidate_OverAPackWithThreeSoundFaults_ReportsAllThreeWithTheirPackFileAndLine` asserts the whole
  list; `ContentValidate_OverAPackDeclaringOneSoundIdTwice_ReportsThatAloneWithItsPackFileAndLine` states
  what the loader's staging does with the fourth.
- **Zero bytes still holds**: `MixerAllocationTests` and `BusAllocationTests` are green with the refusal ring
  in place, and the voice-limit refusal is written on the path they measure.
- **Looked at, not only tested.** Over a pack written by hand with two real WAVE files:
  `econ audio packs/economicon.audio <pack> --play base:thunder --play base:rain --play base:nope --json`
  printed both voices on `economicon.audio:effects` and `:music` at their defs' volumes with `heardAt`, all
  three engine buses, and the unknown sound among the refusals; with `--voices 1` it printed the voice-limit
  refusal naming the sound that gave way, and as text the three lists under the lines every listing of the
  CLI is printed with. `econ content validate` over a pack holding a missing file, a garbled `.wav` and an
  unknown bus printed all three with their pack, file and line and exited 1; with a duplicate sound ID added
  it printed that one and exited 1. `econ info --json` now names `Economicon.Audio` as a presentation
  assembly.

### Notes for review, with their reasons

- `tests/Economicon.Cli.Tests/InfoCommandTests.cs:30` and `tests/Economicon.Quality.Tests/EconProcessTests.cs:50`:
  the expected `econ info` line gained `Economicon.Audio`, because the binary now holds that assembly. The
  guard reads the changed line as a test change; nothing was skipped or weakened.
- `src/Economicon.Audio/PublicAPI.Unshipped.txt`: the project's declared public API, which the build requires
  for every public member (the playing-sound and refusal types, the mixer's and buses' new readers, and the
  JSON writer).
- The four `.github/*.slnf` notes are T1's, from when the audio projects joined the solution filters.

### Follow-ups noticed

- `econ audio` renders no samples: a sound that is playing is reported, but nothing proves the mix out of the
  verb. Writing the next block to a WAVE file under `--out` would let an agent check what it built by ear or
  by bytes; T6, which cross-fades, is where that would earn its place.
- A game's own program has to declare the sound and bus def types' reader itself (questions.md, A2); T7's
  host will want the same twenty lines, and if a third host appears the no-statics exemption is worth
  revisiting.
- `AudioStateJson` and `AudioCommand.WriteText` walk the mixer twice, once each. If the view grows a field,
  both have to gain it; a test over the text would catch that and there is none.

## 2026-12-24 — T5: the compressed format, decoded in blocks

### Decision: which compressed sound format, and whether to own its decoder (T5, 2026-12-24)

**Question:** The engine reads WAVE and one compressed format (goal.md, *Scope*). Which format, and is its
decoder adopted or written here, judged on an AGPL-compatible licence, a NativeAOT publish with warnings as
errors, the two ARM64 CI machines, bytes held per streamed track, and what a mod author can produce?

**Options:**

- **Ogg Vorbis, decoded by NVorbis** (taken). MIT, copyright Andrew Ward, stated in the repo's LICENSE and on
  the package's licence page: AGPL-compatible. "Designed to run in partial trust environments and does not
  require P/Invoke or unsafe code", built for .NET Standard 2.0, latest stable 0.10.5 (16 October 2022); a
  1.0.0-rc.2 prerelease was published 13 July 2026. `VorbisReader` takes a `System.IO.Stream`, reads
  interleaved floats into a caller's buffer with `ReadSamples`, and reports `TotalSamples`, so a track is read
  forwards in blocks out of a pack's file.
- **QOA, with a decoder of our own.** The specification is one page, CC0, and the reference en- and decoder
  "fits in about 400 lines of C" (MIT), so a decoder alone is inside the 150 lines the *Build or adopt* rule
  allows us to own. Against it: 3.2 bits per sample fixed, and on the one published measurement the same
  2h43m track is 333 MB as QOA against 200 MB as Vorbis - two thirds larger for worse quality. Its only
  encoder is `qoaconv`, built from C source; neither page names a sound editor, a DAW or ffmpeg that writes
  it.
- **Opus, decoded by Concentus.** 2.2.3, 17 November 2026, a portable C# port of libopus, and the smallest
  files of the four codecs measured below. But the package "does NOT contain code to parse .ogg or .opus
  container files", so the container is a second package (Concentus.Oggfile) on top - two adopted libraries
  where Vorbis needs one.

**Sources** (opened in this session):

- https://github.com/NVorbis/NVorbis and https://raw.githubusercontent.com/NVorbis/NVorbis/master/LICENSE -
  the MIT text, "Copyright (c) 2020 Andrew Ward"; the README's streaming example and its statement about
  P/Invoke and unsafe code.
- https://www.nuget.org/packages/NVorbis and .../1.0.0-rc.2 - versions, dates, target frameworks and
  dependencies.
- https://github.com/NVorbis/NVorbis/blob/master/NVorbis/VorbisReader.cs - the public constructors
  (`VorbisReader(Stream, bool closeOnDispose = true)`), `ReadSamples`, `SeekTo`, `TotalSamples`, and that the
  file uses no reflection, `dynamic` or `Activator`.
- https://qoaformat.org/ and https://phoboslab.org/log/2023/04/qoa-specification - 3.2 bits per sample, the
  400-line reference en-/decoder, `qoaconv`, and the benchmark table (qoa 333 MB, vorbis 200 MB, mp3 149 MB,
  opus 116 MB, flac 552 MB for the same 1650 MB WAV).
- https://www.nuget.org/packages/Concentus - version, date, frameworks, and "does NOT contain code to parse
  .ogg or .opus container files".

**Measurements** (this session, this PC):

- **NativeAOT with warnings as errors.** `dotnet publish src/Economicon.Cli -c Release -r win-x64
  -p:PublishAot=true` with `<TrimmerRootAssembly Include="NVorbis" />`, which makes the compiler analyse all
  of NVorbis rather than only what `econ` reaches: exit 0, no trim or AOT warning, under the repo's
  `TreatWarningsAsErrors`. `econ.exe` grew from 14,549,504 to 14,787,072 bytes - 233 KB for the whole decoder
  rooted. The publish was run again at the end over the real reader and the same step the CI job now runs,
  and the native binary validated and played the committed file (see *Evidence*).
- **Bytes held per streamed track.** The committed 60-second track decodes to 10,584,000 bytes of samples.
  Read in 4096-frame blocks, the heap held 19,752 bytes half way through and 5,984 at the end (0.10.5), and
  22,240 / 8,472 (1.0.0-rc.2) - a block, not the track.
- **Garbage over the same track.** 8,115,752 to 8,399,144 bytes allocated on 0.10.5, 2,331,664 to 2,346,848 on
  1.0.0-rc.2. None of it is live, and it is allocated on whichever thread decodes rather than on the frame
  thread (T6 owns that path and its allocation test).

**Chosen:** Ogg Vorbis, decoded by NVorbis 0.10.5, for one reason above the rest: a mod author can produce it.
Every sound editor, DAW and converter exports `.ogg`; `.qoa` needs a converter built from C source. A feature
a mod cannot reach is unfinished (.claude/rules/moddability.md), and a format a modder cannot export is one
they cannot ship sound in. The engine already adopts a pure-managed reader of a complex standard format for
exactly this shape of problem (FontStashSharp's TrueType reader, `quality/Packages.props`), a Vorbis decoder
is thousands of lines and far past what *Build or adopt* lets us own, and Ogg Vorbis is also smaller per
second than QOA. The stable 0.10.5 was taken over the 1.0.0-rc.2 prerelease: the property the goal needs -
bytes held bounded by the block - holds in both, the prerelease's advantage is garbage on a background
thread, and moving to 1.0.0 when it ships is a one-line version bump, so the cheaper option to reverse was
taken (*Decide with evidence*). This is also A6 in questions.md, headed "Owner review:", because it adds a
package goal.md does not name.

### Decision: how a pack hands a track to a decoder (T5, 2026-12-24)

**Question:** A music track must not be decoded whole into memory (goal.md, *Done when*), but `ContentPack`
only read a file whole. How does a decoder get at a pack's file?

**Options:**

- **`ContentPack.OpenRead`, a stream per kind of pack** (taken). A folder pack opens the file where it lies,
  so only the reader's buffer is held. An archive hands over the entry's bytes, read through every limit
  exactly as `Read` does, as a `MemoryStream` over them.
- **A stream over the archive entry itself.** `ZipArchiveEntry.Open()` gives a stream that cannot be seeked,
  and the decoder reads the file's last page to learn the track's length, so it cannot open one at all. The
  entry would also come off the archive the loader is reading from, on another thread.
- **Unpack the entry to a temporary file.** `ZipPack`'s own rule is that no entry is ever written to disk.

**Measurement:** the committed 60-second track is 77,341 bytes packed and 10,584,000 bytes of samples, so an
archive holds 0.7% of what the decoded track would cost; a folder pack holds none of it.

**Chosen:** `OpenRead`, with the archive reading its entry whole. The goal's item is about the samples, which
are many times the packed bytes and are never held whole either way, and the limits an archive exists to
enforce stay exactly where they were. A folder pack - what a developer and a loose mod folder use - streams
properly. `MaxFileBytes` is not weighed on a folder pack's stream, because that limit is there to bound the
memory a whole file takes and a stream takes none of it.

### The boundary: how long a sound the engine keeps whole

A file says how long it is in its last Ogg page, and a pack's file is untrusted input: a file claiming to be
hours long would have the engine allocate them before a sample had been decoded - the very bug `ZipPack`
refuses an archive's declared sizes for. `OggVorbis.MostFramesKeptWhole` is 1,048,576 frames, 8 MB of samples
at the mixer's two channels and about 22 seconds at its rate. Past that the file is refused with what it
claimed, and the caller reads it block by block instead, which is what a music voice will do (T6). The
committed minute-long track is the test of that boundary.

### Routine choices (one line each)

- **`.ogg` beside `.wav` rather than instead of it**: a short effect is already samples once read, so nothing
  is saved by compressing it; the compressed format is there for length, not for every sound.
- **`WavRead` renamed `SoundRead`**: both readers now give the same pair, and a second near-duplicate type
  would be one more thing to keep in step (.claude/rules/code-quality.md).
- **No sample-rate check on an Ogg file**, where the WAVE reader has one: every Ogg page carries a checksum,
  so a rate the engine accepted is the rate the encoder wrote, and a voice reads any rate over the mixer's. A
  WAVE header has nothing of the kind, which is why its check stays.
- **A 4096-frame block**: 32 KB at the mixer's two channels, inside the per-core cache of every PC the engine
  targets, about 93 ms of 44.1 kHz audio, and 650 reads a minute rather than tens of thousands.
- **`ReasonFor` reads the decoder's message**: NVorbis reports every refusal of an unreadable file as
  `ArgumentException` and separates them only by message; the two it has tell "no Ogg pages at all" from
  "pages, but no Vorbis audio that decodes".

### The fixtures, and how they were made

Four files are committed beside the audio tests. `chime.wav` and `chime.ogg` are 0.2 seconds at the mixer's
own 48,000 Hz, stereo, 440 Hz left and 660 Hz right under a raised-cosine envelope so the file begins and
ends at silence; the WAVE file holds the 16-bit values the Vorbis file was encoded from, so the pair is the
same audio in two formats and no resampling stands between the test and the comparison. `tone-long.ogg` is 60
seconds of 22,050 Hz mono sweeping 200 to 800 Hz, 77,341 bytes packed. `six-channel.ogg` is 0.05 seconds over
six channels, which is more than the mixer has.

They were written by a throwaway tool under `tmp/` (gitignored, not part of the engine) using
`OggVorbisEncoder` 1.2.2 (MIT, Steve Lillis) - a scratch encoder, never a dependency of the engine; only the
files it wrote are committed. That encoder swallows its first written blocks as the lapping block, so the
audio is written behind a lead-in of silence and the stream begins at frame zero; how long the lead-in has to
be depends on the rate and quality the encoder chose (1024 frames at 48 kHz, 512 at 22,050), so the tool
measures it: encode, decode with NVorbis, and keep the file whose decoded length is the length asked for.

**The tolerance.** `OggVorbisTests` compares every sample of the decoded `chime.ogg` with `chime.wav` at
0.03. The worst sample of the pair is out by between 0.010 and 0.015, measured by tightening the tolerance
until the test failed (0.010 red, 0.015 green). Twice the measured worst leaves room for a decoder whose
floating point rounds differently on the ARM64 machines while still refusing a decode out by more than 3% of
full scale - and a shift of even one sample, or the wrong file played, is out by far more than that, which is
how the test caught the two fixtures that were misaligned before the lead-in was measured.

### What was built, and the evidence

- `OggVorbisBlocks`: one Ogg Vorbis file open for reading forwards, `BlockFrames` at a time, holding one
  block whatever the track's length; mono is spread to both of the mixer's channels as the WAVE reader does.
- `OggVorbis.Read`: the whole sound, for a sound a voice must start without waiting, bounded by
  `MostFramesKeptWhole`.
- `ContentPack.OpenRead` and `PackFile.OpenRead`, with `FolderPack` and `ZipPack` answering it their own ways.
- `PackSounds` reads `.ogg` beside `.wav`, decoding a compressed file out of the open pack file.
- The `native-aot` CI job builds a pack from the very file the audio tests are held to and has the published
  binary validate and play it.

- **The fast check: GREEN** (build 42.3s, fast tests 95.8s, guard scan 6.4s), with 49% of this PC in use by
  other programs.
- Audio tests: `OggVorbisTests` (9) - the pair's rate and length, its samples within the tolerance, an empty
  file, bytes that are not Ogg, a file cut short, a file whose bytes were garbled, six channels, a track past
  what is kept whole, and that the stream handed in is closed. `OggVorbisBlocksTests` (2) - every frame of the
  60-second track out of a real `FolderPack` through `ContentLookup`, and the bytes held half way through and
  at the end. `PackSoundTests` gained `Play_ForASoundWhoseFileIsTheCompressedFormat_PlaysTheSameAudioAsTheWaveOfIt`
  and three damage cases (empty, cut short, garbled), each asserting the pack, the file, the sound's ID in the
  message and that nothing plays.
- Content tests: `PackFileOpenTests` (8) - both kinds of pack give every byte, an archive's stream can be
  seeked, and a missing path, a path out of the pack, a closed pack of either kind and an entry over the file
  size limit are all refused with the pack and the path.
- Quality tests: `CompressedSoundNativeStepsTests` (3) - the native job builds its pack from the committed
  fixture and runs both the validate and the play through the published binary. `NVorbis` joined
  `PresentationAssembly.AdoptedLibraryTypeName`, so no presentation project may name a decoder type in its
  declared public API.
- **Looked at, not only tested.** Over a hand-written pack holding `chime.ogg`:
  `econ audio packs/economicon.audio <pack> --play base:chime --json` printed the voice on
  `economicon.audio:effects` at volume 1 with `heardAt` 1 and no refusals; `econ content validate` over it
  printed no faults and exited 0, and over a copy of the pack whose file was cut to 2800 bytes printed
  `checks base/audio/base/chime.ogg: file-unreadable: Could not play the sound 'base:chime' at
  audio/base/chime.ogg: its Ogg stream holds no Vorbis audio that can be decoded, so it is cut short or
  damaged.` and exited 1. The same three commands were then run against the NativeAOT publish of `econ`
  (`dotnet publish ... -p:PublishAot=true`, exit 0 with no trim or AOT warning): the native binary printed
  the same JSON, exited 0 on the good pack and 1 on the damaged one.
- **ARM64**: the two ARM64 machines (`ubuntu-24.04-arm` and `macos-latest`, `.github/ci-machines.ps1`) run the
  gate, whose fast tests are these tests, so the decoder runs on both as soon as this branch's CI does.

### Notes for review, with their reasons

- `quality/Packages.props:38`: `NVorbis` 0.10.5 added, the decoder of the engine's one compressed sound
  format, for `Economicon.Audio` alone. MIT, pure managed. The decision record above is the reason;
  questions.md A6 carries it for the owner.
- `.github/workflows/ci.yml`: the `native-aot` job gained two steps, because the acceptance asks that the
  decoder *run* in that publish and not only be carried by it. Nothing was removed or allowed to fail.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: the declared public API gained `ContentPack.OpenRead`,
  `PackFile.OpenRead` and `PackFileOpen`, which the build requires for every public member.
- `src/Economicon.Audio/PublicAPI.Unshipped.txt`: the same, for `PackSounds.CompressedFileSuffix`.
- `tests/Economicon.Audio.Tests/PackSoundTests.cs`: the `[TestCase("thunder.ogg", ".wav")]` row became
  `[TestCase("thunder.mp3", ".wav")]`, because this task makes `.ogg` a name the engine does look for. The
  case it stands for - a file name of a format the engine reads neither of - is still covered.
- The `.slnf`, `InfoCommandTests` and `EconProcessTests` notes are T1's and T4's, unchanged.

### Follow-ups noticed

- `Wav.Read` sizes its sample array from the file's data chunk, which is bounded by the pack's
  `MaxFileBytes`, so a 64 MB WAVE file becomes 256 MB of floats. Not a bomb, because the bytes had to arrive
  first, but a WAVE file has no business being that long either; `MostFramesKeptWhole` would fit it too.
- NVorbis 0.10.5 allocates about 8 MB of garbage per minute of decoded audio, 1.0.0-rc.2 about 2.3 MB. When
  1.0.0 ships, the version bump is worth taking for that alone.
- An archive hands a streamed read the entry's bytes rather than streaming them. If a game ever ships music
  inside a zip and the packed bytes matter, `ZipArchiveEntry.DataOffset` (.NET 9) over the engine's own file
  handle would let a stored entry be read where it lies.

## 2026-12-24 - T6: Stream a long track, loop it without a gap and cross-fade into another

### Decision: how far ahead a track is decoded, and on which thread (T6, 2026-12-24)

**Question:** A music voice reads samples the frame thread must never wait for. How much is decoded ahead of
it, and who decodes it?

**Options:**

- **A ring of eight blocks (32,768 frames, 256 KB, about 0.68 s at the mixer's rate), filled by one thread
  per open track** (taken). The block is the 4,096 frames T5 already sized for the readers, so the ring is a
  whole number of them. One thread per track sleeps whenever the ring is full and wakes when the mixer frees
  room.
- **FMOD's default, 400 ms.** Smaller: about 19,200 frames, 150 KB. It is the figure a commercial engine
  ships, but FMOD's own documentation says a stream still stutters when a codec is expensive, because the
  decode buffer is what a slow codec starves.
- **miniaudio's default, two one-second pages (2 s in memory).** Three times the memory per track for a
  margin nothing here needs: the decoder keeps a whole minute of this project's own track ahead of a test
  that renders as fast as it can.
- **A thread-pool work item per refill instead of a thread.** No idle thread per track, but a refill would
  queue behind the content loading and the sim's jobs that share the pool, and the goal asks for no underrun
  over ten minutes.

**Sources:** FMOD Core API, `System::setStreamBufferSize`
(https://www.fmod.com/docs/api/content/generated/FMOD_System_SetStreamBufferSize.html, read 2026-12-24: 400 ms
default decode buffer, 16,384 raw bytes default file buffer) and the low-level overview
(https://documentation.help/fmod-studio-api/lowlevel_introduction.html: a stream holds "a very small amount of
memory" as a ring). miniaudio's programming manual (https://miniaud.io/docs/manual/, read 2026-12-24): "When
streaming sounds, 2 seconds worth of audio data is stored in memory" and "data will be decoded in 1 second
pages".

**Measurement (this PC, Debug):** playing the committed 60-second track to its last frame through the mixer
held 811 KB half way through and 797 KB at the end, where its samples are 23 MB; five minutes of the same
track looping held no more. Rendering 64 sounds and a real looping track for 500 blocks of 512 frames
allocated 0 bytes on the mixing thread.

**Chosen:** the eight-block ring with a thread per track. It sits between the two shipped defaults, it is a
whole number of the decoder's own blocks (no partial-block bookkeeping), and a music track is long-lived and
few in number, so a thread of its own costs an idle thread and buys a refill that never queues behind the
loader. A game with dozens of tracks open at once would pay 256 KB and a thread each; that is the follow-up
below.

### Decision: how a looping track goes back to its first frame (T6, 2026-12-24)

**Question:** A looping track must carry on from its last frame to its first with no gap and no click. How
does the compressed reader get back to the start?

**Options:**

- **Decode the file again from its first byte** (taken). The reader is thrown away, the stream is rewound and
  a new one is made. Costs one header page per pass, on the decoding thread.
- **Seek to sample zero** (`VorbisReader.SeekTo(0)`). One call, no re-read.

**Measurement (experiment, this session):** after `SeekTo(0)` NVorbis 0.10.5 reports its position as 0 but
gives different samples from a fresh read - the first frame came back as 0.0209 where reading the file from
the start gives -0.0000025. A fresh reader over the same rewound stream gives exactly the samples of the first
read, to the bit. Seeking returns the first block without the block it laps with, which at a loop's seam is a
click.

**Chosen:** decoding again from the first byte. It is the only one of the two that gives the samples the file
holds, which is what "no gap and no click" means, and the cost lands on the decoding thread once a pass. The
five-minute test above loops the minute-long track five times and shows no memory growth from it.

### What was built, and the evidence

- `ISoundBlocks`: one sound file open for reading forwards, a block at a time, with `Restart`. Both formats
  answer it, so a track plays the same way whichever it is. `WavBlocks` is new: the WAVE chunk walk now runs
  over a stream, and `Wav.Read` is the whole-sound reader on top of it, exactly as `OggVorbis.Read` sits on
  `OggVorbisBlocks`. That removed the second chunk walk rather than adding one, and brought WAVE files under
  `MostFramesKeptWhole` too, which closes T5's first follow-up.
- `MusicTrack`: the file, its decoding thread, the rate conversion and the ring. The ring holds the mixer's
  own frames, so the rate conversion happens on the decoding thread and the mixing is a gain and an add.
- `Mixer.PlayMusic`, `Mixer.FadeIn` and the `Streaming` voice; `Fade` is now one struct both kinds of voice
  share (a fade out ends the voice, a fade in leaves it at its own volume, both on the quarter cosine T2
  recorded).
- `MusicDef`, `PackMusic`: music by ID through the same lookup and the same override rules as a sound, with
  `CrossFadeTo` for the change a game makes when the music changes. `AudioFile` holds what the two loaders
  share; `Buses.TheBusOf` answers which bus a def names, for both.
- Starvation: silence, a count of stretches and of frames, one refusal per stretch, all three in the JSON.
- A file that goes away under a playing track: a read that fails on the decoding thread would otherwise take
  the process down, so `MusicTrack` catches the one failure that is not a bug there, keeps it as `Fault`,
  plays out what it decoded and ends; the mixer refuses that voice as unplayable with the reason, so the
  music stopping and why are in the same place an agent already reads.
- `econ audio` gained `--music` and `--render`; `econ content validate` now opens every track too.

- **The fast check: GREEN** (build 30.3s, fast tests 119.1s, guard scan 6.1s), with 62% of this PC in use by
  other programs. No new "Notes for review" lines beyond the ones T1 to T5 already have reasons for.
- Audio tests, the ones this task added: `WavBlocksTests` (5), `MusicTrackTests` (7), `MixerMusicTests` (11,
  one of them `[Category("Slow")]`), `PackMusicTests` (13), plus the Ogg restart and refusal-closes-the-stream
  cases, the music case in `AudioStateJsonTests`, and the music track in the two allocation tests. Each
  acceptance item and the test that proves it:
  - *starting an open track waits on nothing*: `PlayMusic_WhileItsDecoderIsHeld_PlaysWhatIsDecodedWithoutWaitingOnIt`
    holds the file open-ended and shows the play and the mix returning inside two seconds with real samples
    and no starvation.
  - *a long track plays to its end, bytes bounded*:
    `Render_ToTheEndOfATrackOfAWholeMinute_PlaysEveryFrameAndHoldsOnlyItsBuffers` and the five-minute slow
    test beside it.
  - *a loop with no gap and no click*: `Render_AcrossTheLoopPointOf(A|An)(Compressed|Uncompressed)Track_CarriesTheWaveformOn`
    renders two whole passes and asserts every sample equals the file's own samples repeated - which a gap, a
    repeated block or a seam that is off by a frame all break. The same assertion at the track level in
    `MusicTrackTests`.
  - *a cross-fade*: `FadeIn_OverATrackFadedOutWithIt_HoldsThePowerSteadyAndLeavesOnlyTheNewTrackPlaying`
    plays one track in the left channel and one in the right, so a single mix reads both gains: full and
    silent at the start, both at the quarter cosine of a quarter turn half way, silent and full at the end,
    with only the new voice left. `PackMusicTests` asserts the same through `CrossFadeTo`.
  - *a starved decoder*: `Render_WhileATracksDecoderIsBehind_PlaysSilenceAndCountsTheStretchOnce` asserts the
    silence, the frames counted, one stretch however long it lasts and the refusal an agent reads; a second
    test shows a decoder that catches up and falls behind again counting two.
- **Looked at, not only tested.** Over a hand-written pack holding the committed 60-second track as
  `mypack:theme`, the short one as `mypack:battle` and a sound beside them:
  `econ audio packs/economicon.audio <pack> --music mypack:theme --play mypack:ping --render 48000` printed
  the track on the music bus, looping, heard at 1, "streaming 32768 frames ahead", with no starved stretch
  over a second of mixing. With `--music mypack:theme --music mypack:battle --render 12000 --json` both tracks
  were playing through the fade, each with its own `ahead`, and the JSON carried `streams`, `starving`,
  `musicVoices` and the `starved` counts. `econ content validate` over the same pack printed no faults and
  exited 0; over a copy whose track was cut to 3,000 bytes it printed
  `checks mypack/audio/mypack/theme.ogg: file-unreadable: Could not play the sound 'mypack:theme' at ...: its
  Ogg stream holds no Vorbis audio that can be decoded, so it is cut short or damaged.` and exited 1.
- **What the CLI run shows that a game would not.** `--render` mixes as fast as the machine can, so a track
  started in the same instant as the render shows starvation a real device never would: the cross-fade run
  above counted one stretch of 12,288 frames because the short track's ring was still filling. At a device's
  pace those frames are 256 ms of wall time, in which the decoder needs about a millisecond.

### Routine choices (one line each)

- **The rate conversion runs on the decoding thread, not in the mixer**: the ring holds the mixer's own
  frames, so mixing a track is a gain and an add, and the interpolation is off the frame thread where the
  performance rule wants it.
- **A track plays on one voice**: asking for one already playing gives back the voice it is on rather than
  starting a second reader of the same ring, which would garble both.
- **Four music voices**: two for a cross-fade and room for a third asked for while one is still fading; past
  that the track playing longest gives way, as a sound's voice does.
- **`PackMusic.Load` runs after `PackSounds.Load`**, which builds the bus tree; with no tree at all it reports
  nothing, because every track would otherwise be faulted for a mistake the bus defs made.
- **Validating opens each track and closes it at once**: a verb that only reports holds no file open after it.
- **The refusal ring counts a starvation once per stretch** (questions.md A8), with the frames beside it.
- **A track measures what it holds by how it grows, not by an absolute figure**: the decoder sizes its own
  buffers for the file it opened (811 KB over the committed minute-long track, and 1,070 KB when the same
  track is looped five times over), so the five-minute test asserts that four more minutes add less than one
  ring (256 KB) to the heap, which is what a reader left behind at a loop would break.
- **A test that waits for the decoder before each render**: a test that renders as fast as it can empties
  the ring and starves on purpose, which says nothing about what a device at its own pace would hear.
- **`Buses` and `Mixer` split into partial files** (`Buses.Load.cs`, `Mixer.Refusals.cs`, `Mixer.Music.cs`):
  both passed the 400-line file limit as this task grew them.

### Follow-ups noticed

- Every track of a load is opened and decoded ahead from the moment the content loads: a pack with thirty
  tracks would hold thirty rings (256 KB each) and thirty sleeping threads. A game that ships that much music
  will want tracks opened on demand, or one decoding thread shared between them.
- `MusicTrack.Dispose` joins its decoding thread, so a file read that never returns would hang a shutdown.
  Nothing in the repo reads from anything but a local file; a device or a network pack would want a bounded
  join.
- Validating a music track proves its header reads and the decoder accepts it, not that every later block
  decodes: a file damaged an hour in is found when it plays, not at load.
- The NativeAOT CI job plays a compressed sound through the published binary but does not stream one. Adding
  `--music` to that step would prove the decoding thread under AOT as well.
- A `starving` flag says what the last mix did while `ahead` says what is in the ring right now, so the two
  can disagree for an instant after a decoder catches up.

## T7 - Open the real device, and keep the game going without one (2026-12-24)

### Decision: which thread mixes, and how the frame and the device hand over (T7, 2026-12-24)

**Question:** The mixer sums voices; the machine's device asks for samples on a thread SDL owns. Which thread
does the summing, and what passes between them, so that neither ever waits on the other?

**Options:**

- **The frame thread mixes ahead into a ring of samples; the device's callback copies out of it** (taken).
  One index each, written by one thread and read by the other through `Volatile`, so there is no lock at all.
  The mixer keeps the single-owner-thread invariant T1 wrote down, and every answer and every reading of it
  stays exact. The ring's depth is the delay before a sound asked for is heard and the stall a frame may take
  before the device runs dry.
- **The device's callback mixes; the game's calls are queued to it.** What FMOD and Wwise do: the audio thread
  owns the voices and a command buffer carries play, stop, fade and bus calls to it. No frame stall can starve
  it, and the delay is one callback. Against it: every call becomes asynchronous, so `Stop`, `SetVolume` and
  `FadeOut` can no longer answer whether the voice was playing, `PackMusic.Play` can no longer ask the mixer
  whether a track is already on (`Mixer.VoiceOf`), `PackSounds` and `PackMusic` can no longer write a refusal
  from the frame thread, and what an agent reads - the voices, the buses, the refusals, the JSON view - has to
  be published across the threads under a sequence lock. That is the whole surface T1 to T6 built.

**Sources (opened this session):**

- SDL3's own audio documentation: the get-more-data callback "may run from any thread, so if you need to
  protect shared data, you should use SDL_LockAudioStream to serialize access; **this lock will be held before
  your callback is called**" (https://wiki.libsdl.org/SDL3/SDL_AudioStreamCallback). That is the lock the frame
  thread must never take, and it is why a mixer the callback touches cannot also be touched by the frame.
- "If you don't open a specific physical device, instead opting for the default, SDL can automatically migrate
  those logical devices to different hardware as circumstances change ... and keep playing; the app doesn't
  even have to know it happened" (https://wiki.libsdl.org/SDL3/CategoryAudio). That is why the device is opened
  on `SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK` and never on a named device.
- `SDL_OpenAudioDeviceStream` "opens audio devices in a paused state, so [SDL_ResumeAudioStreamDevice] is
  required for audio playback to begin" (https://wiki.libsdl.org/SDL3/SDL_ResumeAudioStreamDevice).
- The audio events SDL posts are `SDL_EVENT_AUDIO_DEVICE_ADDED`, `_REMOVED` and `_FORMAT_CHANGED`, and there is
  no event for the system default changing (https://wiki.libsdl.org/SDL3/SDL_EventType,
  https://wiki.libsdl.org/SDL3/SDL_AudioDeviceEvent). `SDL_INIT_AUDIO` "automatically initializes the events
  subsystem" (https://wiki.libsdl.org/SDL3/SDL_Init), and the backend comes from the `SDL_AUDIO_DRIVER` hint,
  which "should be set before SDL is initialized" (https://wiki.libsdl.org/SDL3/SDL_HINT_AUDIO_DRIVER).

**Measurement (experiment, this session):** `econ audio packs/economicon.audio <pack> --play mypack:ping
--device dummy --render 48000` on this PC, with other programs using about half of it: the device played
49,040 frames - a whole second at the mixer's rate, taken at a real device's pace by SDL's own backend - with
2,672 frames still mixed ahead of it and **0 underruns**. The allocation test over the same handover counts 0
bytes for 500 blocks of the frame's mixing and the device's copy together, with 64 sounds and a track playing.

**Chosen:** the frame thread mixes. goal.md's *Performance* table budgets "64 sounds and one music track,
frame thread's share" at a median of 0.1 ms a frame and 0 bytes per frame, which puts the mixing on the frame
thread; T1's own note left "the handover between the frame thread and the device's" to this task and the ring
of samples is exactly that. It keeps every guarantee T1 to T6 proved, where the second option re-derives them
all, and it is much the cheaper of the two to reverse. T7's acceptance wording assumed the second
("the mixing call the callback makes"), so the departure is written up for the owner as A9 in questions.md.

**The number that costs:** 8 blocks of 512 frames, 4,096 frames, **85 ms**. That is how long a sound waits to
be heard and how long a frame may stall before the device runs dry. 512 frames is 10.7 ms, so a frame of a
game at 144 fps mixes one block or none. Both are named constants (`SoundDevice.BlockFrames`, `BlocksAhead`).

### How a test is held to SDL's dummy driver, and what fails if the hold is removed

No check on anyone's PC may open a real device (goal.md, *Risks and unknowns*). The hold is in the test code,
not in the machine or the gate, and it is one line:

- `App` takes `playSound` and `audioDriver`. With `playSound`, it starts `SDL_INIT_AUDIO`, and before it does
  it sets SDL's `SDL_AUDIO_DRIVER` hint to the named backend **at override priority**, which beats SDL's own
  environment variable of that name (the same way the video driver is named). Every test that opens a device
  passes `audioDriver: "dummy"`: `SystemSoundDeviceTests.AppThatPlaysSound`, and `econ audio --device dummy`
  in `AudioCommandTests`. SDL's dummy backend takes samples at a real device's pace and plays none.
- **The test that fails if the hold goes:** `Backend_OfAnAppCreatedForTheseTests_IsSdlsSilentOne` asserts
  `SystemSoundDevice.Backend` is `dummy`. Drop the `audioDriver` argument, or let the machine's variable win,
  and it fails at once - before any test can make a sound.
- No other test in the repo starts SDL's audio subsystem at all: `App` leaves it off unless `playSound` asks
  for it, so a test that does not name a device cannot open one even by accident.

### What was built, and the evidence

- `SoundDevice`: the engine's own seam to a playback device, in `Economicon.Audio`, which names no sound
  library (design sections 10 and 11). It holds the handover ring, the underrun count, the one log line per
  change, and the frame's `Pump`. A subclass answers three things: open, close, and what has become of the
  device. With no device open, `Pump` drops what a device would have taken over the frame, so a sound plays
  out, ends and gives its voice back exactly as it would on one - which is what makes "no device" behave the
  same way rather than merely not crash.
- `SoundDeviceChange`: `None`, `Gone`, `Appeared`. A device that goes is answered by closing and opening the
  machine's current default, which lands on the right device whether or not SDL would have moved the sound by
  itself; the ring still holds what was mixed, so what a player misses is only what SDL had already taken.
- `SystemSoundDevice` (`Economicon.Platform`, where SDL lives): opens
  `SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, ...)` so the system moves the sound to whatever
  the player makes default, resumes it (SDL opens a device paused), and feeds it from the handover in whole
  sample frames. Both SDL callbacks are `[UnmanagedCallersOnly]` static function pointers with a `GCHandle` for
  the instance: nothing is marshalled and nothing allocates, under NativeAOT as well.
- Audio device events reach it through `SDL_AddEventWatch` rather than the frame's event pump, because the
  pump drains every event: a watch runs as the event is posted, so a device is noticed whichever order a host
  pumps things in and even if it pumps no events at all.
- `econ audio --device [backend]` plays the mix on the machine's own device and prints what it played; the
  JSON view carries a `device` object (`playing`, `played`, `ahead`, `underruns`, `underrunFrames`). The
  device-opening code is in a method of its own marked `NoInlining`, so a run that names no device still loads
  no SDL (`Economicon.Cli.WithoutSdl.Tests` is green).

- **The fast check: GREEN** (build 13.9s, fast tests 82.3s, guard scan 6.6s), with 41% of this PC in use by
  other programs. The one new "Notes for review" line is `src/Economicon.Platform/PublicAPI.Unshipped.txt`
  (reason below).
- Each acceptance item and the test that proves it:
  - *the mixer feeds a real SDL3 device, every check under the dummy driver, a test fails if the hold goes*:
    `SystemSoundDeviceTests` (4) - `Backend_OfAnAppCreatedForTheseTests_IsSdlsSilentOne` (the hold),
    `Play_OnTheDefaultDevice_TakesTheMixersSamplesOnSdlsOwnThread` (a tenth of a second really played, 0
    underruns), `SystemSoundDevice_OnAnAppThatStartedNoAudio_SaysSoRatherThanPlayingNothing`,
    `Dispose_OfADevicePlaying_StopsSdlAskingForSamples`.
  - *no device at all: the same calls, the game goes on, one log line*:
    `Play_WithNoDeviceToOpen_SaysSoOnceHoweverManySoundsArePlayed` asserts the single line over 20 sounds, and
    `Pump_WithNoDeviceToOpen_PlaysSoundsOutAndRefusesThemExactlyAsADeviceWould` runs 60 frames of the same
    calls on two mixers, one behind a device and one behind none, and asserts the same refusals, the same
    voices still playing and the same frames mixed ahead.
  - *a device removed, unplugged or changed*:
    `Pump_WhenTheDeviceHasGone_SaysSoOnceAndPlaysOnTheNewDefaultWithALoopingVoiceStillLooping` drives the
    change through the seam with no real device: one log line, the old device closed once, the new default
    opened once, the looping voice still playing and **still heard in the samples the new device takes**, and
    no underrun over the change. `Pump_WhenADeviceAppearsWhereThereWasNone_PlaysOnItAndSaysSoOnce` is the
    other way round.
  - *the callback allocates nothing and the frame never waits on it*:
    `MixerAllocationTests.PumpingASoundDeviceWithEveryVoicePlaying_AllocatesNothingOnEitherThread` counts 0
    bytes over 500 blocks of the frame's mixing and the device's copy with the goal's own 64 sounds and one
    track; `SoundDeviceTests.Pump_WhileTheDevicesCallbackIsInside_ReturnsWithoutWaitingOnIt` and
    `BusTests.SetVolumeAndSetMuted_WhileASoundDevicesCallbackIsInside_ReturnWithoutWaitingOnIt` hold the
    device's thread inside the callback and show play, stop, volume, fade, bus volume, bus mute and the
    frame's own mixing all returning while it is in there.
  - *CI runs the device tests on all three systems with no sound card*: they live in
    `Economicon.Platform.Tests` and `Economicon.Cli.Tests`, which the Windows, Linux x64 and Linux ARM64 gates
    all run (`.github/gate-rest.slnf`, `.github/gate-cli.slnf`), and the driver is named by the test code, so
    no CI file needed changing for this.
  - Also: `Take_OfMoreSamplesThanTheFrameHasMixed_PlaysSilenceAndCountsTheUnderrunOnce` (silence, one stretch
    however long, the frames beside it) and `Take_OfHalfASampleFrame_IsRefusedRatherThanSwappingTheChannelsOver`.
- **Looked at, not only tested.** Over a hand-written pack holding a looping sound:
  `econ audio packs/economicon.audio <pack> --play mypack:ping --device dummy --render 24000` printed
  `device dummy, played 24520 frame(s), 2616 ahead, 0 underrun(s) over 0 frame(s)` with the voice on
  `economicon.audio:effects` heard at 1; the same with `--render 48000 --json` printed
  `"device":{"playing":true,"played":49040,"ahead":2672,"underruns":0,"underrunFrames":0}` beside the voices,
  the buses and the refusals. Without `--device` the JSON carries no `device` at all and no SDL is loaded.

### Routine choices (one line each)

- **The device seam is an abstract class, not an interface**: it carries the handover ring, the log lines and
  the no-device behaviour, which every device shares, and `Clipboard` in `Economicon.Platform` already sets
  that pattern (a system one and a test one behind one abstract type).
- **`SoundDeviceChange` has no `Moved`**: SDL posts no event for the default changing, so nothing could
  produce it; a device that goes is answered by reopening on the current default, which covers removed,
  unplugged and changed alike.
- **`Pump` takes the frame's length in seconds**: with no device it is how much a device would have taken, and
  with one it is ignored. One call for a host either way.
- **The device's log lines sit on `SoundDevice`, not on its subclass**: the one place a run says what became of
  its sound, so a test device and SDL's own say it the same way and a test can assert the single line.
- **`econ audio --device` takes an optional backend name**: `--device dummy` is how a check and an agent watch
  a device work without making a sound on the machine they run on.
- **A local copy of `LogLines` in the audio tests** over sharing the one in the platform tests:
  `Economicon.Testing`, which both test projects reference, has no reference to `Economicon.Core` and so could
  not hold a reader of `JsonLinesLog` without widening a library every project uses.

### Notes for review, with their reasons

- `src/Economicon.Platform/PublicAPI.Unshipped.txt`: `App` takes `playSound` and `audioDriver` (the audio
  subsystem and the backend a test holds it to), and `SystemSoundDevice` with its `Backend` is new.
- `src/Economicon.Audio/PublicAPI.Unshipped.txt`: `SoundDevice`, `SoundDeviceChange` and the `device`
  parameter `AudioStateJson.Write` now takes.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the list of projects a presentation test
  project reaches gained `Economicon.Audio`, because `Economicon.Platform` now answers the audio assembly's
  device seam. The test is the record of that architecture, so the change is the point of it.
- `tests/Economicon.Cli.Tests/AudioCommandTests.cs` is now `[NonParallelizable]`: `--device` opens an App, and
  SDL's state is process-wide with one App at a time.

### Follow-ups noticed

- Nothing in a host pumps a sound device yet: `econ audio --device` is the only caller. T8 wires the frame.
- The ring is pre-filled when the device opens, so the first 85 ms a device plays is whatever the mixer held
  then - silence, in every run so far. A host that loads content before opening the device never notices.
- A default device that changes while both devices are still there is moved by SDL itself and the log says
  nothing, because SDL posts no event for it. Noticing it would mean polling the device list, which allocates.
- `SoundDevice.Played` and the underrun counts are not yet in `econ inspect` or the control API, only in
  `econ audio --json`. T8's frame report is where they belong.
- The 85 ms of lead is a guess backed by one measurement on one machine; T10's ten-minute run on the owner's
  PC is what will say whether it is too shallow under a real load.

## 2026-12-24 - T8: Play from published sim events, at the same state hash and nothing per frame

The frame now carries the sound. `GameHost.OpenSound(mixer, device)` hands a host the mixer a game loaded and
the device it goes out of; every `NextFrame` pumps that device after the views have drawn and before the next
frame, and puts what the sound did into the frame report. A game plays a sound from presentation code, in
answer to the events a tick published and the frame read back out of an `OutboundEvents` buffer; nothing of it
is ever read back into a tick.

### What was built, and the evidence

- `GameHost.Audio.cs` and `SoundFrame.cs` in `Economicon.Host`, the host's part in files of its own.
  `OpenSound` throws if a mixer is already open, and the device and the mixer stay the caller's to dispose:
  a host plays what a game loaded and never owns a game's content.
- The pump sits **after** the views draw and after the picture is submitted: a sound a view started in answer
  to this frame's events is in the samples this frame mixes, and the GPU works while the frame thread mixes.
  How long the last frame was is read from `Stopwatch` here rather than from the render report, because a
  host draws nothing on a frame it only pumps and the sound must run on at a device's pace all the same.
- `_sounding`, a plain `bool`, is what `NextFrame` tests; the pump itself is a `NoInlining` method of its own.
  So the frame of a host that makes no sound names no type of the audio assembly, the way `econ` keeps the
  device out of a verb that plays nothing (`AudioCommand`).
- `HostFrameReport.Sound` is a `SoundFrame?` of numbers alone - voices playing, voices refused, blocks mixed,
  frames played, frames ahead, underruns - so the report names no audio type and reads as `"sound": null` on a
  host with no mixer. This is where T7's follow-up put the device's counts.
- `SoundDevice.BlocksMixed` is new: the blocks the frame thread has mixed over the run, counted where the
  ring is filled. It is also in the `device` object of `econ audio --json`, so the new count is queryable from
  the CLI and not only from a frame.
- `Economicon.Host` now references `Economicon.Audio`, and `Economicon.Host.Tests` links the audio tests'
  fixtures (the scratch pack writer, the def files a modder writes, the module that registers the sound def
  types, the committed sound files, the test device) rather than copying them, as it already links the
  interface tests' helpers.

- **The fast check: GREEN** (build 17.9s, fast tests 102.5s, guard scan 7.5s), with 53% of this PC in use by
  other programs. No new "Notes for review" line beyond the declared public API files and the gate lists.
- Each acceptance item and the test that proves it:
  - *presentation plays sounds from published sim events, through an `OutboundEvents` buffer, host part in its
    own files, a test finds the voices in the JSON view*:
    `Sound_PlayedByAViewFromPublishedSimEvents_ShowsOneVoicePerEventInTheJsonView` starts a real simulation
    whose system publishes two events a tick, drains the buffer in a view, plays the pack's `base:ping` for
    each, and reads one voice per event out of `AudioStateJson`, every one of them on the bus the def names.
    `Report_OfAFrameWithSoundOpen_CountsTheVoicesPlayingTheRefusalsAndTheBlocksMixed` and
    `Report_OfAFrameOfAHostNoMixerWasOpenedOn_SaysThereIsNoSoundAtAll` hold the frame report to both shapes,
    and `OpenSound_OnAHostAlreadyPlayingAMixer_IsRefusedRatherThanLeavingTwoMixersOnOneDevice` to one mixer.
  - *the same state hash with sound and without, proved by comparing the two*:
    `StateHashes_OfARunWithSoundAndTheSameRunWithout_AreTheSameNumbers` runs the same world, the same seed and
    the same ticks twice, once with the frame playing a sound for every event and once with none, and compares
    the store hashes of every tick up to the one both runs are held inside. It also asserts that the run with
    sound really played and that the ticker's own store took more than one hash over those ticks, so the test
    cannot pass on a world that never changed. The ticker was given a table store it counts its ticks in for
    exactly that reason.
  - *the headless stack loads no audio, the way `Economicon.Cli.WithoutSdl.Tests` makes SDL unloadable*:
    `Economicon.Cli.WithoutAudio.Tests`, a project of its own whose build takes `Economicon.Audio.dll` out of
    its own output folder, so the assembly is unloadable for that whole test process. `econ run` of a world of
    the engine's own and of a world built from packs on the disk both tick and pass, and so do `econ info` and
    `econ rules samples`; `econ info --json` and `econ audio` are the negative controls and throw
    `FileNotFoundException`. Why two verbs are left out is A10.
  - *0 bytes per warmed frame with 64 sounds and one music track, and the JSON view counts voices playing,
    voices refused and blocks mixed*: `NextFrame_WithSixtyFourSoundsAndAMusicTrackPlaying_AllocatesNothing`
    counts 0 bytes over 128 measured frames of the host's own `NextFrame`, with the device taking a block
    between frames so every frame really mixes one, and asserts the voices were all still playing and that the
    frames mixed more blocks than they warmed up with. The three counts are asserted in
    `Report_OfAFrameWithSoundOpen_...` above.
  - *a bench scenario measures that same frame, with its budget, baseline not recorded here*:
    `engine:sound-frame`, in `EngineSuite.SoundFrame.cs` with `SoundFrameLoad` and `SoundFramePack`. 256
    warm-up and 2,048 measured blocks of 64 looping sounds and one streamed, looping track out of a pack it
    generates. Budget: median 0.1 ms, 99th percentile 3.45 ms, slowest block 6.9 ms, which are the goal's own
    provisional numbers and no measurement; T10 records the first baseline and may tighten them.
- **Looked at, not only tested.** `econ bench engine --only engine:sound-frame` on this PC, Release, with
  other programs using about half of it: `median 96800 ns, 99th percentile 161600 ns, maximum 1355600 ns,
  hitches 0, bytes 0`, produced `{"voices":65,"music":1,"blockFrames":512,"starvations":0,"starvedFrames":0,
  "refusals":0,"wrotePack":false}` - the track's decoder kept up with 2,304 blocks mixed back to back, and the
  pass allocated nothing. The row reads FAILED only because no baseline for this machine exists yet, which is
  T10's. `econ audio packs/economicon.audio --device dummy --render 24000 --json` printed
  `"device":{"playing":true,"played":24520,"ahead":3640,"blocks":55,"underruns":0,"underrunFrames":0}`: 55
  blocks mixed, 24,520 frames played and 3,640 still waiting, which add up.

### Decision: what the sound bench measures per tick (T8, 2026-12-24)
**Options:** A host frame with a device open, measured first on SDL's silent backend: a device takes samples in
real time while the bench runs frames back to back, so the handover stayed full and the pass mixed 8 blocks
over 4,608 frames for a median of 0 ns - it measured nothing. One block of `Mixer.Render` with no device: one
measured tick is the block the frame thread mixes in one go, and it needs no SDL, no window and no device, so
it runs anywhere and can never make a sound.
**Sources:** The two runs above on this PC, `econ bench presentation --only presentation:sound-frame` and
`econ bench engine --only engine:sound-frame`, Release, 2026-12-24; `SoundDevice.BlockFrames` and
`BlocksAhead` (T7) for why the handover stays full.
**Chosen:** One block with no device, as `engine:sound-frame`. A block is 10.7 ms of sound and a frame at
144 fps mixes one block or none, so the goal's 0.1 ms per frame applies to it unchanged rather than loosened.
Written up for the owner as A11.

### Routine choices (one line each)

- **The frame's sound numbers are a `SoundFrame?` and not six properties on the report**: one nullable value
  says "no mixer was opened" where six zeros would not, and it keeps every audio type out of the report.
- **The pump runs after the views rather than before them**: a sound started this frame is then in this
  frame's block, which is 10.7 ms of sound sooner than the alternative.
- **`Economicon.Host.Tests` links the audio fixtures rather than copying them**: the project already links
  seven helpers from `Economicon.UI.Tests`, so this is the pattern the repo has, and no sound file or pack
  writer exists twice.
- **The ticker of the host's event tests gained a table store**: the hash comparison needs a world whose state
  moves, and the module publishing the events is the one place to move it from.
- **The bench's track is generated, not committed**: no sound file travels in the repository for a
  measurement, and `BenchPackFixture` already writes generated packs for two other scenarios.
- **`NextFrame` was split**: the sound pump pushed it past the 50 lines the build allows, so everything the
  frame reads before a view draws moved into `PumpTheInterface`.

### Notes for review, with their reasons

- `src/Economicon.Audio/PublicAPI.Unshipped.txt`: `SoundDevice.BlocksMixed` is new.
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: `GameHost.OpenSound`, `HostFrameReport.Sound` and the
  `SoundFrame` value the report carries.
- `.github/gate-rest.slnf` and `.github/macos-gate.slnf`: `Economicon.Cli.WithoutAudio.Tests` is added to both,
  so the new fixture runs on every system the gate runs on. No other CI file changed.
- `tests/Economicon.Cli.Tests/EngineSuiteRegistrationTests.cs` and `EngineSuiteTests.cs`: the two expected
  scenario lists gained `engine:sound-frame`, which is what those tests ask for when a scenario is added on
  purpose. It sits before `engine:snapshot-diff`, which stays last for the heap it leaves behind.

### Follow-ups noticed

- **A host cannot open the machine's own device yet.** `GameHost` creates its `App` without SDL's audio
  subsystem and keeps it to itself, so a caller cannot make a `SystemSoundDevice` for it: today a host plays
  sound only through a device a test or a bench hands it. T9's sample has to be heard, so T9 is where the
  host's own device belongs - a `playSound` on the host and an `OpenSound(mixer)` that opens the machine's
  default.
- The frame report's `sound` is not in `econ inspect` or the control API, only in a host's own report JSON.
  No verb builds a host with sound yet; T9's sample is the first that will.
- `engine:sound-frame`'s median on this busy PC, 96,800 ns, sits just under the 0.1 ms the goal gives it.
  T10 measures it on a quiet machine; if a quiet machine is over it, that is a finding about what mixing 65
  voices costs and not a budget to loosen.
- The two negative controls of `Economicon.Cli.WithoutAudio.Tests` throw rather than failing cleanly: an
  unloadable assembly is not a case `econ` is written to report on, and nothing asks it to be.
- T7's `Play_OnTheDefaultDevice_TakesTheMixersSamplesOnSdlsOwnThread` read 1 underrun on one fast-check run of
  this session, with 41% of this PC in use by other programs, and passed on the three runs after it and on
  every other check. It asks a real device for a tenth of a second of sound and holds the frame thread to
  keeping up with it, so a loaded machine can starve it. Nothing of T8 touches that path; the test is where a
  flake on a busy PC would show, and it is worth watching on CI before the goal is finished.

## 2026-12-24 - T9: Prove a data mod and a code mod reach sound, and give the sample one

### What was built, and the evidence

- **`WidgetBell`**, in `testmods/TestMod.Presentation`: the stand-in presentation mod's own sounds, a mixer
  and a pack sounds reader built from the engine's public audio API alone, the way `WidgetShopfront` draws
  pictures from it. The mod project now references `Economicon.Audio` directly rather than reaching it
  through the host.
- **`samples/SampleSoundPack`** and **`samples/SampleSoundModPack`**: what the sample's scene sounds like, as
  two data packs of their own. The first holds `sample.sound:chime` (a sound effect) and `sample.sound:theme`
  (a streamed, looping track), each naming a bus of the engine's own audio pack. The second is data only: it
  ships a chime of its own at the same path, adds `sample.sound.mod:bell` under its own name, and patches the
  effects bus to a quarter volume.
- **`SceneSounds`**, in `samples/SampleScene.Presentation`: the scene's mixer, sounds and track. `SceneView`
  takes one and plays the chime from the frame that saw the recolour press, which is after the pump reads the
  input and before the host mixes the frame's block.
- **`GameHost.OpenSound(Mixer)`** and the host's `playsSound`: a host built with the platform's sound side
  started opens the machine's own default device, owns it and closes it before its App. A host built without
  it says so rather than opening nothing (T7's follow-up asked for exactly this).
- **`SampleScene.Run --sound`**: the sample's switch. Off unless the line asks for it, so every capture test
  stays silent; `econ`-style def types for sound, music and buses are registered by the sample's own module.

- **The fast check: GREEN** (build 75.1s, fast tests 169.0s, guard scan 8.1s), with 73% of this PC in use by
  other programs. No new "Notes for review" line beyond the three declared public API files below.
- Each acceptance item and the test that proves it:
  - *a data-only pack replaces one of the sample pack's sounds and adds one of its own*:
    `PlayTheChime_WithTheDataModLoaded_PlaysTheModsFileUnderTheScenesOwnIdAtTheBusItTurnedDown` renders the
    chime out of the modded load and holds every sample to the mod pack's own committed file, and separately
    asserts the samples are *not* the scene pack's file at the same gain, so a load resolving the ID to the
    wrong pack fails. `Play_ForTheSoundOnlyTheDataModAdds_IsPlayedWithTheModAndRefusedWithoutIt` plays the
    added ID through `PackSounds`, the public path a code mod takes to a sound no code names, and holds the
    unmodded load to refusing it as an unknown sound.
  - *the same pack patches a bus def, which changes the rendered mix*:
    `PlayTheChime_WithTheScenesOwnPacksAlone_PlaysTheSoundPacksFileAtTheVolumeItsDefAsksFor` is the "before":
    the chime at the 0.5 its def asks for. The modded test above is the "after": the same def's 0.5 times the
    0.25 the mod patched onto the bus. Reverting the patch to 1 fails both of the modded tests, which is how
    the pair was checked.
  - *`TestMod.Presentation` plays a sound of its own through the public API only*:
    `ChimeIn_ForTheSoundOnlyThisModShips_PlaysTheModsOwnFile` and
    `Ring_ForTheBellTheBaseGameShips_PlaysThatPacksFile` render the mod's mixer and hold each sound to its own
    pack's file; making `Ring` play the chime instead fails the first of them.
    `PresentationArchitectureTests` already lists `src/Economicon.Audio`, so
    `PresentationMod_HasOnlyPublicAccessToEnginePresentation` covers the new reference with no change.
  - *the visible sample plays a sound effect and a music track, each made by code with its source recorded
    beside the file*: `SampleSceneSound_OnTheFrameTheScenesBoundKeyWasPressedIn_PlaysTheChimeItsPacksHold`
    presses the key the sample's packs bind on an offscreen host and reads the chime out of the mixer, with
    the samples rendered to memory, and asserts a frame nobody pressed anything in plays nothing. How each
    file was made, down to its frequencies, envelope, rate and encoder, is in a README beside it in its pack,
    with the licence (AGPL-3.0-only - both are this repository's own, written by code).
  - *the sample opens a device only when its own switch asks for it*: `Parse_WithTheSoundSwitch_AsksForADevice`
    and `Parse_WithNoSoundSwitch_AsksForNoDevice`; `OpenSound_OnAHostNotBuiltToPlaySound_SaysSoRatherThan`
    `OpeningADevice` holds the host to refusing a device it was not built for. Nothing but the parser's own
    test names `--sound`, so every capture test runs the program without it.
- **Looked at, not only tested.**
  - `econ content validate packs/economicon.audio samples/SampleSoundPack samples/SampleSoundModPack` printed
    the three packs in load order with the reason for each place, every field of all three sound defs with its
    pack, file and line, and **no faults** - and that verb's sound check reads and decodes every sound file and
    opens every track, so the committed files are checked whole, not merely named.
  - `econ audio packs/economicon.audio samples/SampleSoundPack samples/SampleSoundModPack --play`
    `sample.sound:chime --play sample.sound.mod:bell --music sample.sound:theme --device dummy --render 48000`
    `--json` printed the track on the music bus looping and 32,768 frames ahead, the effects bus at
    `"gain":0.25` from the mod's patch, and the device with `"blocks":101,"played":49040,"underruns":0`. The
    one starved stretch at the start is the ring filling before the device pulls, which T6 wrote up.
  - The sample itself, with its switch on:
    `dotnet run --project samples/SampleScene.Run -- --capture <file.png> --tick 2 --press --sound --variant`
    `modded` reported `"sound":{"voicesPlaying":3,"voicesRefused":0,"blocksMixed":17,"framesPlayed":4833,`
    `"framesAhead":3871,"underruns":0}` on this PC, over the seven packs a modded run loads, through SDL's
    own device on the owner's hardware. The same line without `--sound` reported `"sound":null` and loaded
    four packs: no mixer, no device, nothing heard.

### Decision: where the sample's sound defs live (T9, 2026-12-24)
**Options:** *In the pack holding the scene's look* (`SampleScenePack`), where the rest of the scene's
presentation content is. Tried first and working, but `econ content validate` over that pack stops at the
material and input-binding defs, whose def types the engine's command line deliberately does not register
(work/m4-sample/questions.md, A2): the load reports two `unknown-def-type` faults and never reaches the stage
that reads sound files, so the sample's committed sound would have been checked by nothing but its own tests.
*In the sample's base pack*, which `econ content validate` already reads green in CI
(`.github/sample-validation.ps1`): rejected, because the base pack is opened with the simulation modules alone
in several places (`PackRulesTrail`, the canonical-content and def-schema tests), none of which register the
sound def types, and a dependency on the engine's audio pack would make every load of that pack alone report a
missing dependency. *Two packs of its own*, depending on the engine's audio pack and nothing else.
**Sources:** The three runs of `econ content validate` above, on this PC, 2026-12-24; `ModuleCatalog.OfTheEngine`,
which holds `AudioDefsModule` and no render one; `PackRulesTrail` (sim modules only); `SampleValidationTests`
and `.github/sample-validation.ps1` for what CI validates.
**Chosen:** Two packs of their own, `sample.sound` and `sample.sound.mod`, each a pack root with no inner
folder, as the look packs are. Every def type they use is one the engine's command line knows, so validate
reads them whole; no existing load of any other pack changes; and the mod half is still data only. The cost is
two more pack folders in the sample's load order, which is also what makes the mod proof read plainly.

### Routine choices (one line each)

- **`SceneView` takes a nullable `SceneSounds` rather than a callback for the press**: the view already reads
  the bound action's press for its marker, so the scene's own answer to a press belongs in the same place, and
  a run with no sound passes null and reaches nothing.
- **The sound files are generated, not recorded**: the goal puts any creative choice of sound out of scope, so
  the sample needs something audible and nothing more; the same throwaway tool that wrote the audio test
  fixtures (`OggVorbisEncoder` 1.2.2, MIT, never a dependency of the engine) wrote the track.
- **The track is 8 seconds of a four-note figure, each note a whole number of cycles under a raised-cosine
  envelope**: every note begins and ends at silence, so the last frame meets the first and the loop has no
  click; 29,697 bytes packed.
- **`TestMod.Presentation.Tests` links the audio tests' fixtures** rather than copying them, as
  `Economicon.Host.Tests` already does: one scratch pack writer and one def-file writer for all three suites.
- **The expected samples in the sample's tests are read from the committed WAVE files**: a test states what
  the pack holds rather than recomputing the tone the generator wrote, so a replaced or corrupt file fails.
- **`SampleSceneArguments.Parse` grew a `ReadSwitch` helper**: the third valueless option pushed it past the
  50 lines the build allows.

### Notes for review, with their reasons

- `src/Economicon.Host/PublicAPI.Unshipped.txt`: `GameHost.OpenSound(Mixer)` and the constructor's
  `playsSound`, which is how a game opens the machine's own device.
- `samples/SampleScene.Presentation/PublicAPI.Unshipped.txt`: `SceneSounds`, and the `SceneView` constructor
  taking one.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: `WidgetBell`, the mod's own sounds.

### Follow-ups noticed

- **CI does not validate the sample's sound packs.** `.github/sample-validation.ps1` runs two loads, and
  `SampleValidationTests` writes its stand-in reports keyed by how many pack folders a load was given, so a
  third load means a third stand-in report and a changed success message. The sample's sound content is
  checked on every fast check instead, through the same `PackSounds.Load` and `PackMusic.Load` the verb uses
  (`SceneSoundsTests` asserts the load is clean). Worth a third load in that script.
- **`econ content validate` cannot read the sample's look packs.** Two `unknown-def-type` faults for
  `engine:material` and `engine:input-binding` (A2 of m4-sample) predate this goal and are why the sound went
  into packs of its own. A render def types module in `ModuleCatalog.OfTheEngine`, beside the audio one T4
  added, would close it.
- The host's own device is opened on the thread that owns the host, as SDL requires, and a device that is
  unplugged mid-run is handled by `SystemSoundDevice` (T7). Nothing of the sample exercises that by hand.

## 2026-12-24 - Finishing: the full check, the adversary and the hand-over

### The full check on this PC, and the one failure it found

The goal changed `src/Economicon.Host`, so the workflow asks for one local `-Full` run at finish (owner,
2026-12-23: CI draws in software). Build and the guard scan were green; `tests (all)` failed two slow-tier
tests of `SampleSceneContentTests`, both saying the sample program loaded `economicon.audio` where the test
expected `sample` first, and four packs where it expected two (seven where it expected four, modded).

That is the test being stale, not the program being wrong: T9 gave the sample its own sound, so the sample is
now made of four packs - the engine's audio pack with the buses, `sample.sound`, `sample` and `sample.scene` -
loaded in that order in every run, with or without `--sound`, so that both run the same load order. The test's
own comment calls its list "the packs the sample game itself is made of, in load order", so the list and the
modded run's count of further packs (now three mod packs: data, scene look and sound) are what the task
changed. Nothing was loosened: the test still asserts the exact order of the sample's own packs and the exact
total.

- `tests/Economicon.Quality.Tests/SampleSceneContentTests.cs`: `TheScenesOwnPacks` gained `economicon.audio`
  and `sample.sound`, and the modded case's further packs went from 2 to 3, because T9 added two packs to the
  sample and one mod pack to its modded run. Reason for the review notes.

Both tests pass after the change (`dotnet test tests/Economicon.Quality.Tests -c Release --filter
FullyQualifiedName~SampleSceneProgram_StartedOutsideTheCheckout`, 2 passed), and the whole `-Full` check was
re-run after it.

### What the later `-Full` runs read on this PC

Two more `-Full` runs followed the fix. Neither failed anything of this goal, and each failed one
machine-sensitive slow test outside it, which passed on its own straight after:

- Run 2: `InfoJson_ExitsZero_WithTheOneJsonLineOnStandardOutput_AndNothingOnStandardError` read
  `"jobThreads":15` where the test process expected 23. The number is `Environment.ProcessorCount - 1` read
  in two processes started minutes apart, and this PC's usable processors change while the owner's game and
  the agent job come and go, so a run across such a change compares two true counts. Passes alone (1 passed).
- Run 3: `Saves_OfAWorldSixteenTimesTheSize_AllocateOnTheWritingThreadOnlyForTheirChunks` read the same 640
  bytes for all three of its saves, where it asserts the highest reading is above the lowest - it is looking
  for a reading a garbage collection landed in, and under a quiet enough window none did. Passes alone
  (1 passed).

Neither test is this goal's and neither was changed by it beyond the assembly list `econ info` prints. The
fast check is green (`GREEN in 137.7s`), every audio test passed in all three `-Full` runs, and the drawing
tests the local `-Full` run exists for (the sample's captures) passed in runs 2 and 3. CI runs the full check
on all three systems on the pull request.

- Follow-up: both tests above read a machine fact across a window in which it may change. Each would be
  steadier read once (a job-thread count the child reports back, a save window forced to collect), and both
  predate this goal.

### Adversary round 1 (2026-12-24, over cd663767): FIX FIRST

The review re-ran the fast check (`GREEN in 155.7s`), the slow tiers of the host, platform and sample-content
tests, the whole audio suite (164 passed) and `econ bench engine --only engine:sound-frame` (median 94,100 ns,
0 bytes, 0 hitches). It found no process file touched, no suppression, no skipped or removed test, and read
the notes for review as matching this file. It read the two machine-sensitive `-Full` failures above as
correctly judged, and confirmed the a61b1410 expectation change still asserts the exact load order and totals.

Four findings, all taken as tasks (T11 to T14 below); the review's eleven notes are follow-ups at the end of
this entry.

1. **Cross-fading back to a track that is still fading out leaves nothing playing** (`PackMusic.CrossFadeTo`,
   also `Play`). "Already playing" is read as "nothing to do", so the fade-out the previous cross-fade started
   on that track is never cancelled and the track the caller just asked for dies. Shown through the verb:
   `econ audio ... --music many:t0 --music many:t1 --music many:t0 --device dummy --render 120000 --json`
   answers `"playing":[]`. A *Done when* item ("cross-fades into another") is not met for a caller who comes
   back. → **T11**.
2. **All four sound faults are not reported in one run.** goal.md, *Done when*: "reports a missing file, an
   unreadable format, an unknown bus and a duplicate ID with pack, file and line, all in one run"; plan.json
   T4 carried the same words and was marked passing with assumption A4 in their place. A pack holding all four
   reports the duplicate alone. Agreed: this is the goal's own item, not an implementation choice, so it is a
   task and not an assumption. → **T12**.
3. **A pack of music and no buses validates clean and then plays nothing.** `PackMusic.Load` returns early when
   the bus tree is empty, and with no bus defs at all `PackSounds.Load` has no sound def to fault either, so the
   load succeeds and every track is dropped. The same mistake in a sound def is reported. A music-only mod pack
   is the content this hits. → **T13**.
4. **The rate conversion a streamed track goes through has no test on its samples**, and it is the path all of
   this goal's own content takes (the committed `tone-long.ogg` and the sample's `theme.ogg` are 22,050 Hz;
   only the chime pair is 48 kHz, where the step is 1 and the code does nothing). Replacing the interpolation
   with nearest-neighbour leaves all 164 audio tests green. → **T14**.

No finding was disagreed with.

### Follow-ups the review noticed (not tasks)

- The Ogg decoder allocates about 132 KB per second of decoded sound on its own thread (7,915,520 bytes for
  60 s of `tone-long.ogg`); WAV streaming allocates 0 over the same measurement. The frame thread stays at 0,
  which is what the budget is about. Worth reading the collection count in T10's ten-minute run, and the
  NVorbis 1.0.0 bump already noted at T5 cuts it to about a third.
- `engine:sound-frame` holds its budget with about 6% of headroom on this PC under load, and its cost is
  exactly linear in voices (65 to 1,040 voices: 151 to 2,364 microseconds median).
- `econ audio --music <id> --render N` with no `--device` always reports total starvation, because the mix
  runs far faster than real time and the decoder can never keep up. The verb's help should say so, or the
  next agent reads it as a defect.
- `PackMusic.Load` opens every music def at load, each with its own thread and 256 KB ring, played or not
  (64 tracks: 0.64 s and 64 threads). Fine at this size; a game with a large soundtrack wants opening
  deferred to first play.
- A music track inside a zip pack is held whole in memory as compressed bytes, so "without being decoded whole
  into memory" holds literally only for folder packs. Already in the remark; the zip streaming follow-up at T5
  is where it would be closed.
- A second content load with voices playing is documented as needing them stopped first and nothing enforces
  it: a stale `Bus` handle answers full volume, so a hot reload could escape a muted master. Nothing in the
  repo reaches it.
- A silent run of the sample never hands `SceneSounds.Load` to the content load, so a broken sound file in the
  sample's own packs is caught only in a run with `--sound`.
- `Streaming.AddTo` can answer "still playing" for one extra block and count one spurious starvation when a
  fade runs out in the same block the decoder runs dry in. The counts only.
- **For the owner, before merging:** goal.md's last *Done when* item is "the full check is green on all three
  systems, and `tradegame-game`'s check passes unchanged". The three systems are the pull request's own CI.
  `tradegame-game` lives in another checkout, which an agent may not write to, so nobody here has run it: the
  only engine file it imports that this goal changes is `quality/Packages.props`, which gains one package
  entry it does not use, and `Economicon.Core` is untouched. The summary must list it as a check by hand.
- A5 (the control API half of the JSON view waits for a host that owns a mixer) and A4 (which T12 now
  replaces) both belong in the summary's Details.

## 2026-12-24 — T11: a caller can come back to a track that is still fading out

Adversary round 1, finding 1. `PackMusic.CrossFadeTo` and `PackMusic.Play` read "already playing" as
"nothing to do", so the fade out an earlier cross-fade had started on that track kept running and the track
the caller had just asked for died a fade later.

**What changed.** `Fade` now holds one idea, *where the voice stands on the quarter turn*, read the same way
in both directions (`Place`: a fade out counts down to nothing, a fade in counts up from it). Two things fall
out of that:

- A fade that starts over one already running starts at the gain the voice has reached (`Fade.Start`), so
  neither direction steps. That fixes the same mistake on the way out as well: before this, cross-fading away
  from a track still fading *in* jumped it to full scale and then dropped it, which the three-track round trip
  reaches.
- `Fade.BackUp` turns a fade out around: the voice rises back to its own volume over the time it has already
  fallen through, from the gain it had reached. `Mixer.BringMusicBackUp` does it to a music voice,
  `PackMusic.Play` and `PackMusic.CrossFadeTo` call it for the track the caller came back to, and a track that
  is not fading out is still left exactly where it was.

`Mixer.Streaming.Fading` and `Fade.Fading`, both dead, are gone; `Fade.FadingOut` replaces them and is what
`Streaming.BackUp` asks before turning a fade around.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 297.7s`, no new notes for review. The
audio suite is 170 tests (was 164), none skipped. New tests, each shown red before the fix:

- `CrossFadeTo_BackToATrackStillFadingOut_LeavesItTheOnlyOnePlaying`,
  `CrossFadeTo_RoundThreeTracksAndBackToTheFirst_LeavesItTheOnlyOnePlaying` and
  `Play_OfATrackStillFadingOut_LeavesItPlaying` (PackMusicTests) all fail with "was left to die" and "still
  playing" when `PackMusic.cs` alone is reverted.
- `BringMusicBackUp_OnATrackPartWayThroughAFadeOut_CarriesItsGainOnAndEndsAtItsOwnVolume` and
  `FadeOut_OverATrackPartWayThroughAFadeIn_FallsFromTheGainItHadReached` (MixerMusicTests) read the gain
  straight off a track sounding at full scale in one channel. Mutating `Fade.Start` back to `_left = frames`
  gives 0.000131 where 0.7071 is expected (the recovery starts from silence) and 0.99997 where 0.7071 is
  expected (the fade out jumps to full scale).
- `CrossFadingBetweenTwoTracksAndBackAgain_AllocatesNothing` extends MixerAllocationTests: 500 measured rounds
  of `CrossFadeTo` out, `CrossFadeTo` back and `Play`, with nothing rendered between them so every round comes
  back to a track the round before left fading out. 0 bytes.

**Looked at it.** The verb the review reproduced the fault with, with the same scratch pack of two tracks:
`econ audio packs/economicon.audio <pack> --music many:t0 --music many:t1 --music many:t0 --device dummy
--render 120000 --json` now answers one voice playing — `"sound":"many:t0"`, `"heardAt":1`, 0 starvations, 0
underruns — where it answered `"playing":[]` on cd663767.

### Decision: what shape a track comes back in (T11, 2026-12-24)
**Options:** (a) *Jump to its own volume.* One line, but acceptance asks for no step in the samples, and a
jump from part way down a fade is a click a player hears. (b) *Rise over the cross-fade's own `seconds`.* The
caller's number, but a track at 0.99 would then crawl back over the whole fade, and `Play`, which takes no
seconds, would have no number to use at all. (c) *Turn the fade around: rise over the time it has already
fallen through, from the gain it had reached.* One rule for `Play` and `CrossFadeTo` alike, no new parameter,
and exact rather than rounded, because the quarter cosine makes a fade out with a fraction of its length left
sound at the gain a fade in has with the rest of its own length left — so what is still to rise is exactly
what had already fallen.
**Sources:** the shape is this repo's own (the quarter cosine recorded at T2); the readings above are the
experiment. A track one eighth of the way out comes back in one eighth of a fade; one nearly out comes back
over nearly a whole fade, which is what a listener expects of a track that had almost gone.
**Chosen:** (c). Cheap to reverse: `Fade.BackUp` is one line and `Mixer.BringMusicBackUp` would gain a
`seconds` parameter if the owner wants the caller's number instead.

**Follow-up noticed.** What a mixer reports as playing (`PlayingSound`) still says nothing about a fade, so an
agent reads the gain only through `heardAt` in the verb's JSON. Nothing in the repo needs more than that.

## 2026-12-24 — T12: all four sound faults in one validate run

Adversary round 1, finding 2, and the last half of goal.md's *Mistakes are caught at load*. A sound ID a pack
declared twice is the content loader's own fault, found when the def files are read, and reading gated every
check after it, so a pack holding all four sound faults reported the repeat alone and the other three waited
for it to be fixed.

**What changed.** The loader now carries one rule a reader of any def type can hold: *a check across the defs
is told that every def it is handed is whole and resolved, and that every ID any pack mentioned answers one of
them*. A name mentioned twice leaves both true — the repeat takes neither a place in the result nor an entry
among the operations (`DefSet.Reading.TakenAlready`), so what is left is the set the pack would have had
without it. Two calls carry it, both to the new `ContentError.NothingButANameTwice`: `DefSet.Of` resolves past
a reading pass that found nothing else, and `ContentLoad.Complete` runs the attached checks when the faults in
hand are nothing else. Every other fault — a def's own fields wrong, a parent missing or in a circle, a
reference that answers nothing — leaves an ID answering nothing and still stops the checks, so no fault a run
reports is a follow-on of another.

`ContentLoad.Complete` was over the length limit with the extra lines, so the stage after the references moved
into `ContentLoad.Checked`, which takes what the stages before it left as one `TheDefsBound` value. The check
loop that was `AcrossTheDefs` lives there and now counts faults against what it was handed rather than against
zero, so a first check still stops the ones after it when the builder already holds the name mentioned twice.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 161.5s`, no new notes for review. The run
before it was red on `CaptureClockTests.GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock`,
which reads the real clock and ran while other programs used 47% of this PC; it passed on the next run and is
nothing to do with this change (follow-up below). New tests, each shown red before the change:

- `ContentValidate_OverAPackWithAllFourSoundFaults_ReportsAllFourWithTheirPackFileAndLine` (ContentValidateSoundTests)
  asserts the whole list of four — kind, pack, file and line each — over a pack holding a missing sound file, a
  file the engine cannot read, a sound naming an unknown bus, and one of those sounds declared a second time.
  It replaces `ContentValidate_OverAPackDeclaringOneSoundIdTwice_ReportsThatAloneWithItsPackFileAndLine`, which
  stated the behaviour this task changes (the only test rewritten; reason: the task changes that behaviour).
- `Of_ADefIdWrittenTwiceInOnePack_StillRunsTheLaterStageOverTheDefThatBound`,
  `Of_ADefIdWrittenTwiceAndADefFaultToo_ReportsBothAndKeepsTheLaterStageFromRunning` and
  `Of_ADefIdWrittenTwiceAndAReferenceNamingNoDef_ReportsBothAndKeepsTheLaterStageFromRunning` (ContentLoadTests)
  hold the rule itself over the sample def type, so it is stated for every def type and not only for sound.
  The first fails with `later.Ran` false on the old gate; the last two fail if the gate is widened to let any
  fault through, which is the mistake the rule is there to prevent.

The existing content, sound and shipped-pack tests are unchanged and green, which is what proves `--json`
still carries the four beside every other content fault, that the exit code is the one a faulted validate
already gives, that a pack with no sound fault adds nothing, and that a duplicate of any other def type still
reports what it reported before.

**Looked at it.** A scratch pack of the four faults through the verb itself:
`econ content validate packs/economicon.audio tmp/t12/sounds` answers `4 faults` and lists
`binding sounds/defs/audio.json:5:1: def-id-twice-in-pack`, `checks sounds/defs/audio.json:2:53:
file-not-in-pack`, `checks sounds/audio/sounds/garbled.wav: file-unreadable` and
`checks sounds/defs/audio.json:4:106: field-out-of-range`, each naming the pack, the file and the line. The
same pack on cea6ebb1 answered `1 fault`.

### Decision: what a check may assume of a def set whose reading faulted (T12, 2026-12-24)
**Options:** (a) *Leave the staging alone*, which is what T4 took: simple, and the *Done when* item is not met.
(b) *Run the checks over the defs that did bind, whatever faulted.* One run reports the most, but on a reading
fault the set is unresolved — no parent merged, no patch applied, no removal done — so a bus a patch declares
is missing and every sound naming it is reported for a mistake it did not make: follow-on faults, which is
exactly what the staging rule exists to prevent. (c) *Run the checks after a name mentioned twice and after
nothing else*, which is what the two assumptions above state: it is the only one of the three that meets the
goal item without ever reporting a follow-on, because the repeat is applied nowhere.
**Sources:** the loader's own code, read in this session — `DefSet.Reading.TakenAlready`
(src/Economicon.Content/DefSet.Reading.cs:175-205) drops the repeat before it takes a slot or an entry, and
`DefSet.Of` (src/Economicon.Content/DefSet.cs:192-200) and `ContentLoad.Complete` are the two gates. The
experiment is the three ContentLoadTests above: with (b) in place the reference test reports `MissingReference`
*and* runs the check, where the rule chosen keeps the check out of it.
**Chosen:** (c). It lands in `Economicon.Content`, a simulation-tier project every def type goes through, so
what it costs is one sentence every def type now lives under rather than a special case for sound. Cheap to
reverse: deleting the two `NothingButANameTwice` calls puts the old gate back.

**Follow-ups noticed.**

- `CaptureClockTests.GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock` reads the real clock
  with a tolerance of one stretch and fails on a busy PC (100 ms measured where 50 ± 50 ms was expected). The
  owner games while agents work, so a fast test that only holds on an idle PC is one to widen or to move to
  the slow tier. Nothing to do with sound.
- The rules lane is still gated the old way: a pack that mentions a name twice has its rules left uncompiled,
  so a rule-syntax fault in that pack waits for the repeat to be fixed. Nothing in the repo reaches it, and
  widening it means deciding what a compiled rule may assume of such a set, which is its own question.

## 2026-12-24 — T13: a track whose bus no pack holds is reported

Adversary round 1, finding 3. The music stage skipped itself whenever the load held no bus at all
(`mixer.Buses.Count == 0`), which was meant to keep a broken bus tree from being blamed on the tracks. It also
swallowed the opposite case: a pack holding music and no bus def validated clean and then played nothing, with
no fault anywhere to say why.

**What changed.** `Buses` now records whether its own load faulted (`TheTreeFaulted`, internal: nothing outside
the assembly asks), and both stages after it read that instead of guessing from the tree's size.
`PackSounds.Load` drops its own fault-count comparison for the same flag, so one place decides what a faulted
bus load means. `PackMusic.Load` skips only on that flag, so a load that simply holds no bus def runs the
tracks and each is reported for the bus no pack holds, exactly as a sound naming no known bus is — including a
track that names none, which asks for the engine's own music bus.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 392.0s`, no new notes for review. New
tests, each shown red before the change:

- `ContentValidate_OverAMusicPackNoBusDefReaches_PointsAtEachTracksBusField` (ContentValidateSoundTests) runs
  the verb over a music pack with no bus def in the load at all and asserts the fault's kind, pack, file, line,
  bus field and message. On the old gate the same run answered `"ok":true` with zero faults, which is the
  finding itself. Its helper `ValidatedWithoutTheEnginesAudioPack` is the existing one with the engine's audio
  pack left out of the load order.
- `Load_OfAPackHoldingMusicAndNoBusDef_ReportsEachTrackForTheBusNoPackHolds` (PackMusicTests) asserts both
  tracks of such a pack are reported, one fault each, naming the music bus, the pack, the defs file and a line.
- `Load_OfAPackWhoseBusDefsAreWrong_ReportsThoseAndNotTheTracks` holds the other half: a pack whose bus feeds
  one no pack holds reports that alone, and the track naming no bus is not blamed. It fails if the gate is
  dropped rather than narrowed, which is the mistake the gate exists to prevent.
- `Play_ForATrackOnePackHolds_PlaysThatPacksFileOnTheMusicBus` is unchanged and green: a music-only data pack
  beside the engine's own audio pack still loads and plays, so the engine's buses are a requirement of the load
  and not of the pack.

**Looked at it.** A scratch music-only pack through the verb itself. `econ content validate tmp/t13/music`
answers `2 faults` — `checks music/defs/audio.json:2:1: field-out-of-range: Sound 'music:theme', bus: No pack
holds a bus 'economicon.audio:music', which is the bus a sound that names none plays on.` and the same for the
track that named `music:nowhere` — where the run before the change answered no faults at all. The same pack
beside `packs/economicon.audio` answers `no faults`, and
`econ audio packs/economicon.audio tmp/t13/music --music music:theme --render 1024 --json` plays it on
`economicon.audio:music` with no refusal.

Chose a flag on `Buses` over passing the bus load's outcome from `PackSounds.Load` to `PackMusic.Load`: the
three call sites that run the two stages back to back (AudioCommand, ContentCommand, SoundFrameLoad, plus the
sample scene) would each have to carry the value, and the fact belongs to the load that produced it. Cheap to
reverse either way.

**Follow-ups noticed.** Every music fault reads `Sound '<id>'`, because music and sounds share
`AudioFile.Fault`; a track is not a sound, and the message a modder reads should say so. Wording only, nothing
behaves differently.

## 2026-12-24 — T14: the samples a streamed track is resampled to are tested

Adversary round 1, finding 4. `MusicTrack` reads a file recorded at another rate than the mixer's by
interpolating between the pair of the file's own frames an output frame falls between
(src/Economicon.Audio/MusicTrack.cs:226-231), and no test looked at those samples: the only test of the
conversion asserted output frame 0 alone, which falls exactly on the file's frame 0 whatever the code between
them does, and the pair of `chime` fixtures is at the mixer's own 48 kHz, where the conversion has nothing to
do. Nearest neighbour would have passed the whole suite.

**What changed.** Two tests in `MusicTrackTests`, each holding 2,000 output frames — 4,000 samples — to the
straight line between the file's own frames, written out from the file's samples by the test rather than from
the code under test (`TheLineBetween`): output frame n falls n steps of the file's rate over the mixer's into
the file, between the pair of frames it lands between.

- `Ready_OverATrackRecordedBelowTheMixersRate_FollowsTheLineBetweenTheFilesOwnFrames` runs the committed
  `tone-long.ogg`, the 22,050 Hz file this goal's own content is recorded at (the sample's `theme.ogg` is the
  same rate), read against its own first block through a second reader, so the comparison is of decoded
  samples and the lossy encoding stands outside it. Step 0.459375.
- `Ready_OverATrackRecordedAboveTheMixersRate_FollowsTheLineBetweenTheFilesOwnFrames` runs a file the test
  writes at 88,200 Hz, step 1.8375, so `Stepped` pulls more than one of the file's frames per output frame and
  the loop that does it is read too. No committed file is above the mixer's rate, and the step is never a
  whole number, so the fraction between the pair of frames takes 320 different values rather than staying 0.

`Ready_OverATrackRecordedBelowTheMixersRate_StartsAtTheFilesOwnFirstFrame` is gone: the first of the 2,000
frames the new test asserts is that same frame against that same file, so it is a strict subset of it and
nothing it caught is uncaught. Its `TheFileOf(file, whole: false)` branch went with it, replaced by
`TheFirstFramesOf`. `WaveFile.Of` takes the rate to write into the header (it wrote the mixer's own rate and
nothing else), which is what lets a test write a file above the mixer's rate at all; one caller passes
`between:` by name now that an optional parameter sits before it.

**The mutation.** With `frame[channel] = _previous[channel]` in place of the interpolation, 172 of the 174
audio tests stay green and both new tests fail:

| | expected (the line) | nearest neighbour | out by |
|---|---|---|---|
| 22,050 Hz, first mismatch | 0.0352822244 | 0.0225796308 | 0.0127 |
| 88,200 Hz, first mismatch | 0.271205515 | 0.15447998 | 0.1167 |

On the unmutated code every one of the 8,000 samples is inside 0.0000001, which is where the tolerance
`OffTheLine` of 0.000001 comes from: ten times the worst reading measured, four orders of magnitude under what
the mutation costs, and above the last bits of a float so another machine's rounding cannot fail it.

**The conversion was right, not wrong.** Both tests passed on the code as it stood, at a tolerance ten times
tighter than the one committed, so nothing in `MusicTrack` changed; the finding was untested behavior, not a
defect. The invariant the tests state, proved over both steps: a track's output frame n is the file
interpolated at n × (file rate ÷ mixer rate), because `_fraction` accumulates the step and `Stepped` carries
the pair of frames on by as many of the file's frames as the accumulation passed whole numbers.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 340.2s`; the audio suite alone is 173
passed in 9 s. No new notes for review: the removed test is recorded above and the guard scan raised nothing.

**Looked at it.** `econ audio packs/economicon.audio samples/SampleSoundPack --music sample.sound:theme
--render 48000 --device dummy --json` plays the sample's 22,050 Hz theme through the real device path for a
second: `"played":49040`, `"underruns":0`, the track `"ahead":32768` with its ring full and `"starving":false`,
starved only over the first 5,120 frames while the decoding thread started. The same run without a device
(`--render 96000`) reports starved the whole way with `"ahead":0`, which is the render loop mixing two seconds
of audio in milliseconds rather than anything wrong with the track: with a device pumping in real time the
decoder keeps the ring full.

**Follow-ups noticed.** None from this task. `CaptureClockTests.GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock`
failed once at the start of this session (100 ms where 50 ± 50 ms was expected) and passed on its own on a
re-run; it is already written down as a follow-up under T12 and has nothing to do with sound.

## 2026-12-24 — every task but the timings now passes

With T14 green, T10 is the only task left and it is held by design: the plan parked it with
"waits on a quiet window the orchestrator arranges" because its numbers are only worth recording on an idle
machine, and this PC ran at 51 to 69 per cent busy through the checks in this session. No other task is
workable, so no session should pick one up until that window exists. Nothing is wrong with the repo: the
fast check is green and the branch is pushed.

What T10 needs when the window comes: a Release run of the bench scenario T8 added (median frame-thread share
of 64 sounds and one music track at most 0.1 ms, exactly 0 bytes per frame), a ten-minute run of the same load
with 0 underruns read from the starvation count in the JSON view, and the scenario's first baseline for this
PC committed. A miss is recorded and left open rather than worked around (goal.md, *Performance*).

## 2026-12-24 — the starvation allocation test no longer depends on scheduling

`MixerAllocationTests.Render_WhileAMusicTracksDecoderIsBehind_AllocatesNothing` failed the gate at the end of
this session with "the one stretch of silence was counted more than once: Expected 1 But was 2", on a PC 62
per cent busy. Not T14's doing — the task changed tests in `MusicTrackTests` alone — and not a bug in the
mixer: the test held the track's file and then rendered until the first starvation, but holding the file does
not stop the decoding thread from writing the frames it had already decoded into `_source`. On a busy PC that
thread is scheduled after the mixer has seen the ring empty, so its last frames end the stretch of silence and
the next one is counted again. A check that only holds on an idle PC is wrong (docs/agents/workflow.md).

**What changed.** The setup is now ordered so no frame can arrive after the silence begins (`StarvedOnce`):
the test waits for the decoder to fill the ring to the brim, which is where it sleeps rather than sitting
inside a read, and only then holds the file; it then empties the ring a block at a time but never renders over
a ring the decoder may still add to, and waits for the decoding thread to park at the held read before
measuring. `HeldStream` gained `Parked`, which says whether a read is stopped at its gate — the point after
which a decoder can give nothing more. The assertion is unchanged at `Starvations == 1`, and a new one checks
the silence had not begun before the decoder parked, so the test fails rather than passing vacuously if the
ordering ever stops holding.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 247.5s`. The test passed four times in a
row with twelve cores spinning flat out beside it (818, 799, 793 and 843 ms), where the old one failed on a
PC merely 62 per cent busy. It still catches what its assertion is for: with the `if (!starving)` guard around
`_starvations++` defeated (`var starving = false && ...`), it fails with 520 where 1 is expected — one count
per render rather than one for the stretch.

**Why a test changed, in one line.** The test was rewritten because it was timing-dependent, not because the
work needed it to pass: the behavior asserted is the same and the mutation above proves it.

## Adversary round 2 (2026-12-24, over 0a48ba04): SHIP

Round 2 confirmed round 1's four fixes and swept nothing new, as the finish-goal skill asks. It worked in its
own throwaway worktree (detached at 0a48ba04, since removed); the goal branch was never touched. It re-ran the
fast check there (`GREEN in 614.2s`), `Economicon.Audio.Tests` (173 passed, 0 skipped),
`ContentValidateSoundTests` (8 passed) and `ContentLoadTests` (10 passed), and read the notes for review as
unchanged from round 1. `git diff cd663767..HEAD --name-only` over the process paths is empty: no suppression,
no skipped test, no loosened budget, no re-recorded baseline, no process file or goal.md touched.

**No findings.** Each fix is in the code, reproduces round 1's demonstration, and is held by a test that goes
red when the fix alone is reverted:

1. **T11, coming back to a fading track.** `PackMusic.Play` and `CrossFadeTo` call `Mixer.BringMusicBackUp`.
   Round 1's command now answers `"playing":[{"voice":1,"sound":"many:t0",...}]`, `"underruns":0`, where it
   answered `"playing":[]`. With the two `BringMusicBackUp` calls removed, `PackMusicTests` fails 3 of 18
   (`CrossFadeTo_BackToATrackStillFadingOut_...`, `..._RoundThreeTracksAndBackToTheFirst_...`,
   `Play_OfATrackStillFadingOut_...`); with `Fade.Start`'s step back at `_left = frames`, two fade tests fail.
2. **T12, all four faults in one run.** A scratch pack holding all four answers `4 faults` with pack, file and
   line on each. With `ContentError.NothingButANameTwice` reduced to `faults.Count == 0` (the old gate) the
   run reports the duplicate alone and three tests fail. Widening that gate to let any fault through is caught
   by two `ContentLoadTests`, so the no-follow-on-faults staging rule cannot be loosened silently either.
3. **T13, a music-only pack.** It now answers `1 fault` naming each track's bus field. With `PackMusic.Load`'s
   gate put back to `mixer.Buses.Count == 0` the pack validates clean and the tracks are dropped - the finding
   itself - and two tests fail. Round 2 also checked `TheTreeFaulted` cannot drift from the old count:
   every path in `Buses.Load` that faults sets it, every path that builds the tree returns before it, and an
   empty def list faults nothing.
4. **T14, resampling.** Round 1's own mutation (`frame[channel] = _previous[channel]` for the interpolation)
   now fails 2 of 173 - the 22,050 Hz and the 88,200 Hz line tests - where it left all 164 green in round 1.

Round 2 also re-checked the one test this diff rewrote
(`MixerAllocationTests.Render_WhileAMusicTracksDecoderIsBehind_AllocatesNothing`) for a quietly weakened
check: with the once-per-stretch guard defeated it still fails, so it is not weakened.

### What round 2 noticed beside the fixes (not findings)

- **`Fade.BackUp` climbs back faster than this file's own record says, and the comment was wrong.** It passes
  `_frames * (1 - Place)` into `In`, and `Start` then multiplies by `(1 - Place)` again, so the climb runs
  over the square of the fraction the fade had fallen through rather than over the time it fell. Measured on a
  24,000-frame fade: fallen 3,000 frames (gain 0.981) rises back over 367; fallen 6,000 over 1,484; fallen
  12,000 (gain 0.707) over 5,967. The gain stays continuous and the voice always reaches its own volume, so
  T11's fix functions and its tests hold; only the duration differs from what T11's entry claims, and fade
  shapes are the agents' to choose (goal.md, *Agents decide*). The comment on `BackUp` is corrected in this
  session to say what the code does. **Follow-up:** `BackUp() => In(_frames)` would give exactly the logged
  intent, because `Start` already cuts a new fade to the part of the climb that is left; it is a one-line
  change, but it moves behavior and so wants its own test rather than an untested edit in a review session.
- A real regression in either starvation test costs the gate about nine minutes rather than seconds, because
  each spins out its decoding patience before failing (~4m30s each).
- The reinstated check stage can report a fault over a def whose own in-pack patch was dropped as the
  duplicate, so the first-declared text is judged rather than the patched one. Already documented in
  `DefSet.Reading.cs` and A4; a pack may not operate on its own def, so nothing in the repo reaches it.

### The local full check at finish

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this PC: `GREEN in 1,314.1s` (build 99.3s, tests (all)
1,194.0s, guard scan 20.6s). The goal changed `src/Economicon.Host`, which is why it ran here as well as on
CI (workflow doc, *Review once per goal*). Nothing failed, including the drawing tests the local run exists
for. The notes for review are the same list round 1 read, each with its reason in this file.

## 2026-12-24 — the starved-decoder test failed the gate once more, and what was done about it

After round 2 reported SHIP, the fast check in this session came back **RED in 587.6s** on one test:
`MixerAllocationTests.Render_WhileAMusicTracksDecoderIsBehind_AllocatesNothing`, at the wait this session's
predecessor added - "the decoding thread never parked at the held read" - with other programs using 71% of
this PC during the tests. Nothing of this session's own work can reach it: the only code change here is a
corrected XML comment on `Fade.BackUp`.

**What was tried.** The test passed 12 times running alone (795 to 911 ms) and the whole audio suite passed
three times over (173 tests, 10 to 15 s), so the failure did not reproduce outside a full gate run with every
test project going at once. Reading the two sides did not settle it either: after the ring is drained to
under a block the decoder has about 3,500 frames of room and at most one `_source` block (512 frames, and
`chime.ogg` is at the mixer's own rate, so no resampling stretches it) to fill it from, after which `Pull`
must read the held file and park - which is why it parks within two renders on an idle PC. Why it did not
inside ten seconds under that load is not established: the message cannot tell "the decoder never parked"
apart from "the ring never emptied", because the condition is the two together.

**What changed.** The assertion now reports the state it failed in - frames ahead of the ring's size, whether
a read is parked, whether the track ended, the track's fault and the starvation count - so the next failure
says which half of the condition was false instead of leaving the next session to guess. Nothing was
loosened: the condition, the patience and the `Starvations == 1` assertion are untouched. The fast check is
`GREEN in 132.5s` after it.

**Left open for the owner.** This is the second gate failure of the same test on a busy PC, and the first fix
for it was this goal's own work in the session before. Twice is a pattern, not a flake to be written off, and
"a check that only holds on an idle PC is wrong" (docs/agents/workflow.md). The finish-goal skill adds no
tasks after a second adversary round, so it goes to the owner in the summary as an open item rather than
being worked here: a review session that also builds outgrows its context, and the next failure now carries
the numbers that would say what to fix.

## 2026-12-24 — T10: the sound frame measured in a quiet window (orchestrator)

**Conditions.** The owner away, every agent process on the PC suspended, 2 per cent of the processor in use before the
first run, no game; Release build of this branch with `origin/main` (`cc1e2b9d`) merged, inside the agent job on
processors 16 to 31.

**The frame thread's share.** `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --only
engine:sound-frame --json`, eight runs: median 91.1 to 92.8 us against 100 us, 99th percentile 94.2 to 104.0 us, slowest
block 159.5 us, 0 bytes and 0 hitches in every run. The first baseline comes from the last five of them, run with
`--record`: 92.5 / 95.5 / 143.0 us. No existing line of `baselines.jsonl` changed. Those five
ran beside the ten minutes below, on other processors.

**Ten minutes.** 600.0 s on this PC's own sound device (WASAPI, every bus at volume 0) with 64 looping sounds and the
sample's Ogg track, pumped 144 times a second: **0 underruns, 0 starvations**, 56,256 blocks, 0 refusals, 65 voices still
playing at the end. A pump cost 88.7 us at the median, 182.2 at the 99th percentile and 1,230.6 at worst; 0 bytes on the
frame thread; no frame came more than one frame late. `econ audio` gives up on a device after 30 s, so a scratch program
over the public API ran it (`sound-ten 600 <packs/economicon.audio> <samples/SampleSoundPack>`), and the counts are
`SoundDevice.Underruns` and `Mixer.Starvations`, the numbers the JSON view prints. The program:

```csharp
// Plays 64 looping sounds and one music track on this PC's own sound device at a volume of nothing, pumped
// once a frame at 144 frames a second, and prints what the device and the mixer counted.
using System.Diagnostics; using System.Globalization;
using Economicon.Audio; using Economicon.Content; using Economicon.Core; using Economicon.Platform; using Economicon.Sim;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var seconds = double.Parse(args[0]); var packsAt = args[1]; var samplePack = args[2];
var module = (IModule)Activator.CreateInstance(typeof(Economicon.Cli.ModuleCatalog).Assembly.GetType("Economicon.Cli.AudioDefsModule")!, true)!;
using var packs = PackSet.Open([packsAt, samplePack]);
var mixer = new Mixer(65); var sounds = new PackSounds(packs.Lookup, mixer); using var music = new PackMusic(packs.Lookup, mixer);
var load = ContentLoad.Of(packs, ModuleDefTypes.Of(module), new RuleValueCatalogue([]), (defs, faults) => { sounds.Load(defs, faults); music.Load(defs, faults); });
if (!load.Ok) { foreach (var e in load.Errors) Console.WriteLine(e.Message); return 3; }
for (var at = 0; at < mixer.Buses.Count; at++) { mixer.Buses.SetVolume(mixer.Buses.BusAt(at), 0f); }
var noise = new float[Mixer.SampleRate * 8 * Mixer.Channels]; var r = new Random(1); for (var i = 0; i < noise.Length; i++) noise[i] = r.NextSingle() - 0.5f;
var held = new Sound(noise, Mixer.SampleRate); var bus = mixer.Buses.Find(Buses.DefaultBus);
for (var v = 0; v < 64; v++) mixer.Play(held, bus, 1f, 1f, loops: true);
music.Play(new NamespacedId("sample.sound:theme"));
using var app = new App(createGpuDevice: false, playSound: true); using var device = new SystemSoundDevice(app);
Console.WriteLine($"backend {SystemSoundDevice.Backend}, opened {device.Play(mixer)}, voices {mixer.Playing}, music {mixer.PlayingMusic}");
var frames = (long)(seconds * 144); var took = new long[frames]; var frame = Stopwatch.Frequency / 144.0; var start = Stopwatch.GetTimestamp();
var bytes = GC.GetAllocatedBytesForCurrentThread(); var collections = GC.CollectionCount(0); long late = 0;
for (long f = 0; f < frames; f++) {
    var due = start + (long)((f + 1) * frame); var a = Stopwatch.GetTimestamp(); device.Pump(1f / 144f); took[f] = Stopwatch.GetTimestamp() - a;
    if (Stopwatch.GetTimestamp() > due + frame) late++;
    while (due - Stopwatch.GetTimestamp() > Stopwatch.Frequency / 500) Thread.Sleep(1);
    while (Stopwatch.GetTimestamp() < due) Thread.SpinWait(20);
}
bytes = GC.GetAllocatedBytesForCurrentThread() - bytes; Array.Sort(took); double Us(long t) => t * 1e6 / Stopwatch.Frequency;
Console.WriteLine($"seconds {Stopwatch.GetElapsedTime(start).TotalSeconds:F1} played {device.Played / (double)Mixer.SampleRate:F1} s, blocks {device.BlocksMixed}, UNDERRUNS {device.Underruns} ({device.UnderrunFrames} frames), STARVATIONS {mixer.Starvations}, refusals {mixer.Refusals}, voices {mixer.Playing}+{mixer.PlayingMusic}");
Console.WriteLine($"pump a frame: median {Us(took[frames / 2]):F1} us, p99 {Us(took[frames * 99 / 100]):F1}, max {Us(took[^1]):F1}; {bytes} bytes on the frame thread, {collections = GC.CollectionCount(0) - collections} collections, {late} frames more than one frame late");
return 0;
```

## 2026-12-24 — the starved-decoder test's wait (orchestrator)

The audio tests give a decoder 60 s instead of 10 s to answer, and `HeldStream` holds a read for 2 minutes instead of 30 s,
so a held file cannot let go inside such a wait. These are how long a test waits before it calls a decoder dead, not
budgets: every assertion is as it was. The cause is inferred, not proven: reading the ring's two sides shows no lost
wake-up, and the failure came in a check that took 587.6 s instead of about 130 on a PC short of memory, where a stall of
the whole test process past 10 s ends the wait without looking again. Audio tests after it: 173 passed.

**Merging main.** `ContentCommand` now runs the sound check and the screens check in one stage (`TheDefsOf`), with the
sound half in `ContentCommand.Sound.cs`.

## 2026-12-25 - After the goal: a long track is held to a short one, not to a number of bytes
The first Mac run with music in it (51765688128) had `Ready_OverATrackFarLongerThanItsRing_...` red: 1.50 MB held against a limit of
1.05 MB that was measured on Windows alone. A probe on macOS ARM64 read a steady 1.25 to 1.41 MB, four tracks in a row, no more at the
end than half way through and all given back on dispose; Windows x64 reads 0.79 MB. So the track is not at fault and its fixed cost
differs by machine. The test now compares it with a short looping track that has given as many frames, and its own end with its own
half way, each within one ring (256 KB). With every decoded block kept it was red, 5.2 MB over. Green on macOS ARM64 five times, and
the whole project three times (run 51776690877). **Owner review: this replaces a fixed limit of 1.05 MB; no other limit moved.**
