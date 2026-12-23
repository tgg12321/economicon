<!-- SPDX-License-Identifier: AGPL-3.0-only -->

# A mod of the idle game, in files alone

This folder is a whole mod. It holds two files and no code, and it changes a quarter of what the idle game
plays by: a good, the recipe that makes it, the workshop that runs that recipe and an upgrade, all added; four
of the game's own definitions replaced; four more patched a field at a time; and the game's last link taken
away. Copy the folder, change the two files, and you have your own.

Nothing in the game or the engine knows this mod exists. It is handed to a run as one more pack, after the
game's own.

## The two files

- `samples/IdleGameMod/pack/pack.json` — what the mod is: its ID (`idle.mod`), its version, the game versions
  it fits, the pack it needs loaded first (`idle`), and `"carriesCode": false`, which says it is files alone.
  A pack that declares no assembly and says it carries none is refused if it ships one anyway.
- `samples/IdleGameMod/pack/defs/changes.json` — every change. Each entry names the kind of definition it
  touches (`idle:good`, `idle:recipe`, `idle:workshop-kind`, `idle:upgrade`), the ID it touches, and one of
  four operations:
  - `add` — a definition of your own, under your own pack's name (`idle.mod:gem`).
  - `replace` — the game's definition written anew, every field of it yours.
  - `patch` — the fields you name, the rest left as the game has them.
  - `remove` — the definition gone, with everything that named it.

Your IDs go under your own pack name (`idle.mod:` here), so two mods that add a gem never collide. The game's
IDs (`idle:`) are what you replace, patch and remove.

## Check it before you play it

Run this from the folder holding `econ`, which is also how the paths read in a checkout:

```
econ content validate samples/IdleGame/pack samples/IdleGameMod/pack --json
```

It exits 0 and prints both packs in the order they load, the mod second and following the game it depends on,
with every definition read rather than the manifests alone. A mistake in your file — an unknown field, an ID
nothing declares, a number out of its range — is reported with the pack, the file and the line it is on, and
the command exits 1. Nothing is silently ignored.

## Play it

```
econ run scenarios/idle-mod.json
```

The run prints `World built from 2 packs: idle 1.0.0, idle.mod 1.0.0` and writes a report naming the stock of
every good the modded game has — the one this mod adds among them, the one it removes nowhere — and what
selling each has earned. That is the mod's own workshop making the mod's own good, in a game whose code was
built without knowing either.

To play your own copy, point the same scenario's pack list at your folder instead.

## Make it your own

1. Copy this folder beside the game's own pack.
2. In `samples/IdleGameMod/pack/pack.json`, give it an ID nobody else uses and start its version at `1.0.0`.
3. In `samples/IdleGameMod/pack/defs/changes.json`, put your own changes, with your own IDs under your pack's
   name.
4. Run the check above. Then play it.

A mod of files alone can go no further than the definitions a game declares. A mod that needs a rule of its
own carries code, which is trusted and runs with the game's own privileges; that is a different kind of mod,
and `samples/IdleGameCodeMod/README.md` is its example.
