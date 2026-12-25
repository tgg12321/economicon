# Questions for the owner

Nothing is waiting on the owner. Planning parked no question: every open choice this goal leaves is an
implementation choice an agent makes with evidence (goal.md, *Agents decide*), and goal.md says to take the
recommended option and log it here as an assumption headed "Owner review:".

Assumptions appear below as `A<n>` entries as the work makes them. The one the plan already expects is the
compressed format and its decoder (T5): if it adopts a package goal.md does not name, that entry carries the
package, its licence and the evidence.

## A1 (T2, 2026-12-24): A sound in a pack states its loudness, speed and looping every time
**Question:** Should a sound's loudness, speed and looping be fields a pack may leave out, with the engine
filling in a default, or fields every sound states?

**Options:**
- **Every sound states them** (taken). A def file in this engine holds no optional number: the binder takes a
  field that is `required` or of a nullable reference type, and refuses a nullable value type outright
  (src/Economicon.Content/DefFieldType.cs:64-90, src/Economicon.Content/DefTypeRegistry.cs:166). The engine's
  other defs are the same shape: `MaterialDef`'s shader, colour and opacity are all required and only its
  texture, a string, is optional (src/Economicon.Render/MaterialDef.cs:8-21). A pack that wants defaults
  writes one sound def with the plain values and gives the rest a `parent`, which is what the content system's
  own inheritance is for.
- **Teach the binder optional numbers.** Unwrapping `Nullable<T>` in `DefFieldType.KindOfOneValue` would
  probably be a few lines, but it lands in `Economicon.Content`, a simulation-tier project, and brings
  questions this goal has no need to answer: what an absent field does to the content fingerprint, and what
  `patch` and `remove` mean for one. That is a change to the def system, not to sound.

**Chosen:** every sound states its loudness, speed and looping. It is what the def system already does, it
costs a modder three short fields on a def they are writing anyway, and nothing about it is hard to undo.

**To change it later:** making the three fields optional is a change in the content project plus a one-line
change here; defs already written would keep working, because a field that is there is read the same way.

## A2 (T4, 2026-12-24): The def types for sound live with whoever loads them, not in the audio code
**Question:** Where do the sound and bus def types get registered, so that `econ content validate`, a game
and a mod all reach them?

**Options:**
- **Whoever loads them declares the reader** (taken). A def type is bound with a reader a source generator
  writes, and such a reader keeps what it reads with in static fields of its own. A presentation assembly of
  this engine keeps no static field at all
  (tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:218), so `Economicon.Audio` cannot hold
  one; the sample's own drawing program is exempted for exactly this reason and nothing else
  (work/m4-sample/questions.md, A1). So `econ` declares the reader and the module that registers the two def
  types (src/Economicon.Cli/SoundDefJson.cs, src/Economicon.Cli/AudioDefsModule.cs), and a game's own program
  writes the same twenty lines. T7's host does the same.
- **Exempt the audio assembly from the no-statics rule** as the sample program is exempted. It would save a
  game those twenty lines, but it widens an architecture rule for a convenience, and the rule is what keeps a
  presentation assembly from holding anything two worlds in one process could share.
- **Register them from a headless project**, as the sample base pack's module does for its own def types.
  Not available: naming `BusDef` would make that project reference presentation, which the same test forbids.

**Chosen:** `econ` declares the reader and the module. The def types still reach a load the one way every def
type does, through a module of the catalog, so a data mod adding or replacing a sound needs nothing new.

**To change it later:** moving the reader into `Economicon.Audio` would mean widening the no-statics rule and
deleting two files from `econ`; nothing else would change, because callers name the def type IDs
(`Buses.DefType`, `PackSounds.DefType`) and not the module.

## A3 (T4, 2026-12-24): The sound and bus content load as one check, buses first
**Question:** Should the buses and the sounds be two checks a caller hands the loader in order, or one?

**Options:**
- **One check, the buses first** (taken). `PackSounds.Load` now builds the bus tree and then reads the
  sounds. The loader runs the checks a caller attached in order and stops after the first that finds
  anything (src/Economicon.Content/ContentLoad.cs:190-205), so two checks meant a run that reported a bus
  fault said nothing at all about the sounds, and a caller that passed them the wrong way round got every
  sound reported as naming a bus no pack holds. One check makes the order impossible to get wrong and reports
  the sounds' faults in the same run as long as the tree built.
- **Two checks the caller orders.** What T3 left behind. It reads more plainly at the call site and lets a
  host load buses alone, which nothing wants.

**Chosen:** one check. A tree that could not be built still stops the sounds, because every sound would
otherwise be reported for a mistake it did not make; that is one line with its reason in `PackSounds.Load`.

**To change it later:** splitting them again is moving three lines out of `PackSounds.Load` and passing
`mixer.Buses.Load` beside it at each of the four call sites.

## A4 (T12, 2026-12-24): A sound named twice is reported beside every other sound fault of the run
**Question:** One run over a pack holding all four sound faults is to report all four (goal.md, *Done when*).
A sound ID a pack declares twice is the content loader's own fault, found when the def files are read, and
reading gated every check after it for every def type the engine has. What may a check assume of a def set
whose reading faulted, and does that gate change?

**Options:**
- **Let the checks run after a name mentioned twice, and after nothing else** (taken). A check is told two
  things and no more: every def it is handed is whole and resolved, and every ID any pack mentioned answers
  one of them. A name mentioned twice leaves both true, because the repeat is applied nowhere - it takes
  neither a place in the result nor an entry among the operations
  (`src/Economicon.Content/DefSet.Reading.cs:175-205`) - so what the checks see is the set the pack would
  have had without the repeat, fully resolved. Every other fault breaks one of the two, and still stops the
  checks: a def whose own fields are wrong, a parent that is missing or in a circle, or a reference that
  answers nothing all leave an ID answering nothing, where a check would blame a def for a mistake the load
  has already told. Two lines carry it: `DefSet.Of` resolves past a reading pass that found nothing else, and
  `ContentLoad.Complete` runs the checks when the faults in hand are nothing else.
- **Leave the staging alone** (what T4 took). A pack declaring one sound ID twice reported that alone and ran
  no check, so the three sound faults waited for it to be fixed. Simple, and the *Done when* item is not met.
- **Let the checks run over the defs that did bind, whatever faulted.** One run would report the most, but a
  check would then run over an unresolved set - no parent merged, no patch applied, no removal done - where a
  bus declared by a patch is missing and every sound naming it is reported for a mistake it did not make.
- **Have the audio check find the duplicate itself.** Not available: the check is handed the merged defs,
  where a duplicate no longer exists.

**Chosen:** the first. It is the one option that meets the goal's *Done when* item without ever reporting a
fault that is a follow-on of another, and the rule it adds is a sentence a reader of any def type can hold:
the checks see a whole, resolved set in which every ID answers. The cost it has is that the loader's choice of
which of two same-named defs stands - the first - is now something a check reads, where before it was
invisible; `ContentValidate_OverAPackWithAllFourSoundFaults_ReportsAllFourWithTheirPackFileAndLine` states it.

**To change it later:** putting the gate back is deleting the `ContentError.NothingButANameTwice` call in
`DefSet.Of` and the one in `ContentLoad.Complete`, and the three tests in `ContentLoadTests` that hold the
rule; the sound test would go back to reporting the name twice over alone.

## A5 (T4, 2026-12-24): What is playing is reachable from econ now and from the control API at T7
**Question:** The JSON view was to be reachable from `econ` and from the control API the way the other
presentation views are. Where does the control API read it from?

**Options:**
- **From `econ audio` now, from the control API when a host owns a mixer** (taken). Every method the control
  API serves belongs to a served world (src/Economicon.Cli/ServedMethods.cs:198-213), and a served world is
  the headless stack, which goal.md says must not load the audio project at all (goal.md, *Done when*, "The
  simulation never knows"). Nothing a served world holds owns a mixer, and giving it one would break that
  item. So T4 gives the writer (`AudioStateJson`) and the verb `econ audio`, which loads a pack set's buses
  and sounds through the API a game uses, plays what it was told to and prints the view with `--json`; T7,
  which opens the device inside the game host, is where a presentation host owns a mixer and can serve the
  same writer.
- **Put a mixer on the served world.** It would answer the letter of the item and break the goal item above.
- **Wait for T7 for the whole view.** It would leave T5 and T6 with nothing to read their own work by.

**Chosen:** the verb now, the served method with the device at T7. The writer is one static class either
host calls, so nothing is rewritten when T7 arrives.

**To change it later:** serving it is one entry in `ServedMethods`, one line in `ServedWorld.Methods` and a
handler that calls `AudioStateJson.Write` on the host's mixer.

## A6 (T5, 2026-12-24): Owner review: music and long sounds use Ogg Vorbis, read by an adopted library
**Question:** The engine reads one compressed sound format beside WAVE. Which format, and is its decoder
adopted or written here?

**Options:**
- **Ogg Vorbis, decoded by NVorbis 0.10.5** (taken). MIT, copyright Andrew Ward; pure managed, no P/Invoke
  and no unsafe code. A publish of `econ` with NativeAOT and the whole library forced into the compiler's
  analysis came out clean under the repo's warnings-as-errors, and added 233 KB to the binary. Reading the
  committed 60-second track in blocks held about 20 KB at a time, where its samples are 10.6 MB. Every sound
  editor, DAW and converter exports `.ogg`.
- **QOA, with a decoder of our own.** The specification is one page and public domain, and a decoder is small
  enough for the *Build or adopt* rule to let us own it. Against it: two thirds larger files than Vorbis for
  worse quality on the only published measurement, and its one encoder has to be built from C source, so a
  modder could not easily make a file the engine reads.
- **Opus, decoded by Concentus.** The smallest files, but the package does not read the Ogg container at all,
  so it would mean two adopted libraries instead of one.

**Chosen:** Ogg Vorbis with NVorbis. Moddability decided it: a format a modder cannot export is one they
cannot ship sound in. The engine already adopts a pure-managed reader of a complex standard format for the
same shape of problem (the TrueType reader behind the fonts). The stable release was taken over the 1.0.0
prerelease because the property the goal needs holds in both and a version bump is cheap to make later. The
full record, with the sources and the measurements, is in progress.md, T5.

**To change it later:** the decoder lives behind `OggVorbis` and `OggVorbisBlocks`, whose types no public API
names, so another library or a decoder of our own is a change to those two files, the package reference, and
the committed fixtures the tests read. The format a pack ships would change with it, so content already
written for a game would have to be re-exported - which is the part that gets expensive once a game ships.

## A7 (T6, 2026-12-24): Music is its own kind of pack entry, not a very long sound
**Question:** Does a music track reuse the sound def, with length deciding whether it streams, or get a def
type of its own?

**Options:**
- **Its own def type, `engine:music`** (taken). A pack writes a def with a file, a volume and whether it
  loops. No pitch field, because nothing in the engine pitches a track; the bus it plays on when it names none
  is the music bus rather than the effects one. The engine holds its file open from the load and reads it as
  it plays.
- **One def type for both, length deciding.** A sound whose file is longer than the engine keeps whole would
  stream instead. Against it: whether a file is held in memory or read from disk as it plays would depend on
  how long it happens to be, so a modder who shortened a track would silently change how the engine plays it,
  and a short file could never be streamed on purpose.

**Chosen:** its own def type. The two are played different ways and a modder should be able to see which one
they are asking for. Both are found at exactly the same place in a pack - the audio folder, under the pack the
def's ID names - so overriding a track is overriding a file, the same as a sound.

**To change it later:** `MusicDef` and `PackMusic` would merge into `SoundDef` and `PackSounds`, and every
pack's music entries would have to be rewritten as sound entries - cheap now, a content migration once a game
ships music.

## A8 (T6, 2026-12-24): A decoder that cannot keep up is reported where every other sound fault is
**Question:** A track whose decoder falls behind plays silence. Where is that reported, given the mixer has no
logger and building a sentence while mixing would cost the frame?

**Options:**
- **Among the sounds the mixer refused, once per stretch, with counts beside it** (taken). The mixer already
  remembers the last sounds it would not play, with the reason, and both the audio verb and the JSON view
  print them. A stretch of silence adds one of those however long it lasts, and two running numbers - how many
  stretches there were and how many frames of silence they came to - sit beside the voices in the same JSON.
- **A log line through the engine's logger.** The mixer would have to be given a logger it has no other use
  for, and the one place a game reads what sound did would become two.

**Chosen:** the refusals. It is where every other reason a sound is not heard already goes, it costs the frame
nothing (the sentence is written once, at startup), and an agent reads the count and the reason from the same
line as the voices. The device work (T7) may still want a logger of its own for a device that disappears; this
decides only where a starved decoder is reported.

**To change it later:** one more call beside the refusal, wherever the mixer gets a logger.

## A9 (T7, 2026-12-24): Owner review: the frame mixes the sound and the device only copies it
**Question:** The mixer and the machine's device run on two threads. Which thread mixes, and how do the two
hand over without either waiting on the other?

**Options:**
- **The frame thread mixes ahead into a ring and the device's callback copies out of it** (taken). The mixer
  stays the one thread's that made it, so everything T1 to T6 proved about starting, changing, stopping and
  reading voices still holds word for word. The callback does nothing but copy: it allocates nothing, takes no
  lock and never waits on the game. The cost is the ring's depth, which is both how long a sound waits to be
  heard and how long a frame may stall before the device runs dry: 8 blocks of 512 frames, 85 ms.
- **The device's callback mixes, and the game's calls are queued to it.** Lowest delay and no stall can starve
  it, because the audio thread never waits for a frame. But every call a game makes would become asynchronous:
  `Stop` and the other answers could no longer say whether a voice was playing, `PackMusic` could no longer ask
  the mixer whether a track is already on, and everything an agent reads - what is playing, the buses, the
  refusals - would have to be published to the frame thread through a snapshot. That is a rewrite of the whole
  surface this goal built, and T7's own wording ("the mixing call the callback makes") assumed it.

**Chosen:** the frame mixes. goal.md's own speed table budgets "64 sounds and one music track, **frame thread's
share**" at 0.1 ms a frame and 0 bytes, which puts the mixing on the frame thread; the first option is the one
that keeps every guarantee already proved, and it is far the cheaper of the two to reverse. The 85 ms of lead
is two constants (`SoundDevice.BlockFrames` and `BlocksAhead`): a shallower ring means less delay before a
click is heard and less room for a frame to stall, and a deeper one the other way round.

**To change it later:** the second option would be a new task of its own: a queue of calls into the mixer, a
published snapshot for everything read back, and new meanings for the answers `Stop`, `SetVolume`, `FadeOut`
and `PackMusic.Play` give. Nothing outside `Economicon.Audio` and `Economicon.Platform` would change.

## A10 (T8, 2026-12-24): Two reading verbs do load sound, because reading content is their job
**Question:** What is "the headless stack loads no audio" held to, when `econ content validate` reads sound
defs and `econ info --json` names every assembly the build holds?
**Options:**
- *Hold every verb to it*: `econ info --json` could stop naming the audio assembly and the engine's catalog
  could stop registering the sound def types, which would undo T4 (`econ content validate` reporting a
  missing sound file, an unknown bus and a duplicate ID) and the assembly list `econ info` prints.
- *Hold the simulation and its content load to it* (chosen): a world ticked from a scenario, with or without
  packs on the disk, loads no audio; the two verbs whose whole job is reading content about sound do load it,
  and stand in the test as its negative controls.
**Chosen:** The second. Measured first: with `Economicon.Audio.dll` taken out of the folder,
`econ run scenarios/diag-load.json` and `econ run scenarios/pack-load.json` both pass, `econ info` passes, and
`econ content validate` and `econ info --json` throw `FileNotFoundException`. The goal's own words are "the
simulation never knows" and "the headless stack does not load the audio project"; the headless stack is
`Economicon.Core` through `Economicon.Session` (`LayerDependencyTests`), and none of it references the audio
assembly at all. `Economicon.Cli` is not a headless project (`PresentationArchitectureTests`): the same binary
runs `econ bench presentation`, which draws.
**To change it later:** `EngineDescription.OfThisBuild` would have to name the audio assembly some other way
than through a type of it, and the sound def types would have to move out of the engine's catalog into a
module a game or a check passes in - which would mean a game naming them, where today every verb that reads
content knows them.

## A11 (T8, 2026-12-24): The sound bench measures a block of mixing, with no device open
**Question:** What should the `sound-frame` bench scenario run per measured tick, so the number means the
frame thread's share of 64 sounds and a music track?
**Options:**
- *A host frame with a device open*: closest to what a game does, and what the allocation test measures. Tried
  first, on SDL's silent backend: a device takes its samples in real time and the bench runs its frames back
  to back, so the handover stayed full and the pass mixed 8 blocks over 4,608 frames - median 0 ns, measuring
  nothing.
- *One block of the mixer's own render, no device* (chosen): one measured tick mixes one block of 512 sample
  frames, which is what the frame thread does in one go when the device has room. 2,048 measured blocks read
  a median of 96,800 ns on the owner's PC with other programs using about half of it, 0 bytes, 0 starvations
  and 65 voices still playing.
**Chosen:** The second, as `engine:sound-frame`. It needs no window, no SDL and no device, so it runs on any
machine and in CI, and it can never make a sound. A block is 10.7 ms of sound, more than a frame at 144 fps
holds, and a frame mixes one block or none, so the goal's 0.1 ms per frame is the right budget for it
unchanged. What a device costs beyond this is its own thread's copy, which the allocation tests measure.
**To change it later:** the scenario would have to pace itself at real time, or take the samples itself in
place of the device, and either would make the measured tick something other than one block of mixing.
