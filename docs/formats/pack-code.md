# The code a pack carries

A content pack may carry code: .NET assemblies that bring modules, and the modules bring stores, systems,
commands and def types. This is what a mod is, and the base game's own pack is loaded exactly the same way
(design principle 3). This file says what a pack has to declare to carry code, what the loader does with it,
what a host can see before any of it runs, and every reason the loader refuses.

## Mod code is not sandboxed

**Code a pack carries runs with the game's permissions.** There is no sandbox, no permission list and no
restricted API surface: a mod's assembly can read and write your files, open the network and start processes,
exactly like the game itself (design section 7.1, which is where this policy is decided). This is how other
moddable C# games work, and the engine does not pretend otherwise.

What the engine gives instead of a sandbox is *knowing in advance*. A pack has to say in its manifest that it
carries code, the game can list every pack that does and every assembly each one brings - with no module made
and no line of that code run yet - and a player can leave any pack out before the run starts. A game is
expected to put that list in front of the player. The loader's job is to be exact about what would run, not
to make it safe.

The one thing the loader does protect is the host: every byte comes out of the pack through the content
reader, so the folder a pack sits in is never searched for a file, and an assembly lying beside a mod can
never be loaded in place of the engine's own.

## What a pack declares

Two manifest fields, in `pack.json` (see the manifest's own fields for the rest):

| Field | Required | What it is |
|-------|----------|------------|
| `carriesCode` | no | Whether this pack brings assemblies at all. `false` when left out. A game shows this to a player, so it is a statement the pack makes, not something inferred from its files. |
| `assemblies` | only when `carriesCode` is `true` | The assemblies the pack carries, in the order they load, each an object with `path` and `runs`. |

Each entry of `assemblies`:

| Field | Required | What it is |
|-------|----------|------------|
| `path` | yes | Where the file is inside the pack, with forward slashes, never leaving the pack. |
| `runs` | yes | `"simulation"` or `"presentation"`: which half of the engine this assembly's code runs in. There is no default, because a typo in the word would put presentation code in the simulation. |

The two fields have to agree with each other: `carriesCode` true with an empty or missing `assemblies` is
refused, and so is an `assemblies` entry in a pack that says `carriesCode` is false. A host decides whether to
load a pack's code from the one field, so the field can never be the quieter of the two.

```json
{
  "id": "testmod",
  "version": "1.0.0",
  "gameVersions": "(,)",
  "dependencies": [],
  "carriesCode": true,
  "assemblies": [{ "path": "code/TestMod.dll", "runs": "simulation" }]
}
```

### The assembly itself

Two things have to be true of the file, and both are read from the assembly's own metadata before any of its
code runs:

- **It is stamped with a determinism tier.** A simulation assembly is built from a project that sets
  `<EconomiconSimTier>` (`L` for lockstep, `A` for authority), which writes the stamp. The manifest saying
  `"simulation"` is a claim; the stamp is what the assembly was *compiled* under, with the determinism bans
  enforced by the compiler (design section 5). A simulation assembly with no stamp is refused. A presentation
  assembly carries none and is held to none: the sim never ticks it, which is what tier `P` says.
- **It declares what it brings**, in one line. A simulation assembly declares its modules:

  ```csharp
  [assembly: DeclaredModules(typeof(WidgetModule), typeof(FloorModule))]
  ```

  and a presentation assembly declares its screens:

  ```csharp
  [assembly: DeclaredScreens(typeof(FloorScreens))]
  ```

  The loader makes exactly these types and reads no other type of the assembly - nothing is scanned (design
  section 4.6). A declared type has to be a concrete module with a constructor that takes no arguments, and
  its module ID has to be under the pack's own ID (`testmod:workshop-floor` in the pack `testmod`). A type the
  list omits is never made.

## What the loader does

1. **Packs load in the resolved load order of the set**, and within a pack its assemblies load in the order
   the manifest names them. The same packs give the same assemblies and the same modules in the same order on
   every machine.
2. **A headless run reads only the simulation assemblies.** An assembly marked `"presentation"` is listed,
   with the reason it was left alone, and its file is never opened: a headless host draws nothing, so loading
   it would add nothing to the run. A host that draws asks for both halves (`LoadedCode.Of(packs, without,
   draws: true)`) and gets the presentation assemblies loaded beside the simulation ones.
3. **Each pack's code goes in a context of its own.** The engine assemblies a mod was built against resolve to
   the host's own copies - the host always wins, so a pack can never shadow the engine with a copy it ships -
   while a private library a pack carries beside its mod stays that pack's own. Two packs may therefore carry
   different builds of the same library without either breaking.
4. **A pack may be built on another pack's code only by naming it** in the manifest's `dependencies`. This is
   checked from the assembly's references before any of its code runs, so a run is refused up front rather
   than started and then broken by a pack the player turned off.
5. **The modules are made last.** Loading, listing and the tier stamp all come first; resolving the declared
   types and calling their constructors is the first moment a pack's own code runs.
6. **A presentation assembly is in no fingerprint.** It takes no part in a simulation, so the content
   fingerprint a save, a replay or a joining peer compares carries the hashes of the simulation assemblies
   and the libraries they are built on, and never a presentation assembly's - whether the host loaded one or
   not. A game window and a headless run of the same packs therefore agree.
7. **The screens are made the same way, from the other half.** `PackScreens.Of(code)` reads what each
   presentation assembly declares and makes it, exactly as `PackModules.Of(code)` does for the simulation
   half. What it hands back is one `IPackScreens` per declared type, each of which registers the view models
   its pack's layout files bind to, subscribes to the publications it reads, and hands back the bindings a
   screen of that pack is built with. A headless run resolves none, and is not at fault for it.
8. **A native build loads no mod code at all.** The build games ship as cannot compile code at run time, so it
   refuses every pack that carries code rather than loading part of one.

## What a host can see first

`LoadedCode` lists every pack that carries code with what became of each assembly, before a module is made
from any of it; `LoadedCode.Of(packs, without)` leaves named packs out, and a pack named there has none of
its files opened. The same listing is on the CLI, which is how an agent looks at it without a game:

```
$ econ content code mods/testmod
1 code pack
  1 testmod 1.0.0
    1 assembly
      code/TestMod.dll@simulation L loaded
    2 hashed files
      code/TestLibrary.dll 0x9F2C1A7B40D5E318
      code/TestMod.dll 0xF12D43DBA943A373
no faults
```

```
$ econ content code mods/testmod --json
{"ok":true,...,"code":{"total":1,"skipped":0,"limit":50,"shown":[{"id":"testmod","version":"1.0.0",
 "assemblies":{"total":1,"skipped":0,"limit":50,"shown":[
   {"path":"code/TestMod.dll","runs":"simulation","tier":"L","loaded":true,"skipped":null}]},
 "hashed":{"total":2,"skipped":0,"limit":50,"shown":[
   {"path":"code/TestLibrary.dll","hash":"0x9F2C1A7B40D5E318"},
   {"path":"code/TestMod.dll","hash":"0xF12D43DBA943A373"}]}}]},
 "errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}
```

`assemblies` is what became of each assembly the manifest names; `hashed` is every file of the pack whose
bytes became an assembly, by path, with a hash over exactly those bytes. A private library the pack's code
turned out to need is in `hashed` and in no manifest, and an assembly the load left unread is in neither: its
file was never opened, so there are no bytes of it to hash. `hashed` is the code part of the content
fingerprint a run over these packs takes, which is what tells two builds of one mod under one version apart.

`code` and `validate` are the two `econ content` verbs that load pack code: `validate` loads it for the
fingerprint it prints and lists none of it. `--limit` and `--skip` page every list, as on every other verb.

## What the loader refuses

A refusal is a content fault like any other: it names the pack and the file, it is reported rather than
thrown, and no world is built from a set that has one. Loading a pack stops at its first refused assembly,
because an assembly that was refused says nothing about the next one.

The manifest's own faults, found before a file is opened:

| Fault | When |
|-------|------|
| `code-with-no-assembly-named` | `carriesCode` is true and the pack names no assembly. |
| `assembly-named-without-code` | An assembly is named by a pack that says it carries no code. |
| `missing-field` | An entry has no `path`, or does not say whether it runs in the simulation or the presentation. |
| `unknown-field` | An entry has a field other than those two. |
| `wrong-field-type` | `assemblies` is not a list, an entry is not an object, or `path` or `runs` is not text. |
| `path-not-inside-pack` | A `path` leaves the pack, or is not a path inside it. |
| `file-not-in-pack` | The pack carries no file at that path. |

The loader's own, each read from the file or the assembly's metadata before the code runs:

| Fault | When |
|-------|------|
| `file-unreadable` | The file is there but could not be read. |
| `file-is-not-an-assembly` | The runtime will not load these bytes: a build cut short, a source file under a built file's name, an archive. |
| `assembly-not-stamped-with-tier` | The assembly carries no determinism tier stamp, so nothing says which rules it was built under. |
| `code-from-an-undeclared-pack` | The assembly is built on another pack's assembly without this pack naming that pack among its dependencies. Both packs and the file are named, because the fix is in one pack's manifest. |
| `assembly-declares-no-module` | The assembly declares no module, so loading it would add nothing to a run. |
| `declared-module-unusable` | A declared type is not a module, is abstract, cannot be made without arguments, or is missing from the declaration. Every such type in one assembly is reported in one message. |
| `module-id-outside-its-pack` | The code of a pack declares a module whose ID is under another pack's ID. |
| `duplicate-module-id` | Two packs declare a module of the same ID, which no world can tell apart. |
| `module-threw-when-made` | A declared module's constructor threw. |
| `code-needs-a-missing-member` | Making a declared module needed a type or member this run does not have, which is what a mod built against a different engine version looks like. |
| `host-loads-no-code` | The pack carries code and this is a native build, which loads none. |
| `assembly-declares-no-screens` | A presentation assembly declares no screens, so loading it would draw nothing. |
| `declared-screens-unusable` | A declared type is not a pack's screens, is abstract, cannot be made without arguments, or is missing from the declaration. Every such type in one assembly is reported in one message. |
| `screens-id-outside-its-pack` | The screens a pack brings call themselves by an ID under another pack's ID. |
| `screens-threw-when-made` | Declared screens' constructor threw. |

A refusal reads as one line with where it was and what was wrong:

```
$ econ content code mods/brokenmod
0 code packs
1 fault
  reading brokenmod/code/BrokenMod.dll: file-is-not-an-assembly: this file is not a .NET assembly the runtime can load: Bad IL format.
```
