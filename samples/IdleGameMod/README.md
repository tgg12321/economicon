<!-- SPDX-License-Identifier: AGPL-3.0-only -->

# A mod of the idle game, in files alone

This folder is a whole mod. It holds five files and no code, and it changes a quarter of what the idle game
plays by: a good, the recipe that makes it, the workshop that runs that recipe and an upgrade, all added; four
of the game's own definitions replaced; four more patched a field at a time; and the game's last link taken
away. It also restyles one of the game's screens and adds a language the game never shipped. Copy the folder,
change the files, and you have your own.

Nothing in the game or the engine knows this mod exists. It is handed to a run as one more pack, after the
game's own.

The mod is two packs: what the game plays by, under `samples/IdleGameMod/pack`, and what its screens look
like and say, under `samples/IdleGameMod/screens`. They are apart for the same reason the game's own packs
are: a run that plays the simulation with no window reads the first and nothing of the second, so a screen, a
style or a wording in the first would be read as a definition of a kind nobody declared.

## The files the game plays by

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

## The files its screens are drawn and worded from

- `samples/IdleGameMod/screens/pack.json` — the second pack's own manifest. Its ID is `idle.mod.screens`, it
  needs the game's screens pack (`idle.screens`) loaded first, and it carries no code either.
- `samples/IdleGameMod/screens/defs/look.json` — the restyle. The game's theme styles each kind of widget
  once, so a colour patched straight onto one of its styles would change every screen that holds a table, a
  button or a line of text. To restyle one screen alone, this mod does two things:
  1. it patches every widget of the market screen to carry a style class of its own — one line each,
     `{ "type": "engine:widget", "id": "idle.screens:sell", "patch": { "styleClass": "market" } }`;
  2. it declares styles for that class under the game's own theme, each naming the kind of widget it styles
     (`"widget": "engine:button"`) and the class (`"styleClass": "market"`).

  A class style is laid over the plain style of its kind field by field, so each entry names only the colours
  it changes and the screen keeps the game's own spacing, sizes and fonts. Every other screen is untouched.
  One part of a screen is not its own to restyle: the strip of headers across a table is styled by the class
  `header` of the table kind, whatever class the table itself carries, so a style for that class restyles the
  headers of every table in the game.
- `samples/IdleGameMod/screens/defs/texts.json` — the language. A language is a definition like any other:

  ```
  { "type": "engine:ui-language", "id": "idle.mod.screens:german", "code": "de", "isDefault": false }
  ```

  and every line you word in it is one more definition naming the line it words, the language and the words:

  ```
  { "type": "engine:ui-text", "id": "idle.mod.screens:market-heading.de",
    "text": "idle.screens:market-heading", "language": "de", "value": "Markt" }
  ```

  The game declares English as the language every line falls back to, so you need not word every line: this
  mod words the market screen's and leaves the rest, and a player reading the game in German sees those in
  English rather than blank. Which language is in use is the player's own setting, kept with the window size
  and the keys, and a change to it acts at the next start.

## Check it before you play it

Run this from the folder holding `econ`, which is also how the paths read in a checkout:

```
econ content validate samples/IdleGame/pack samples/IdleGameMod/pack --json
econ content validate samples/IdleGame/pack samples/IdleGameScreens samples/IdleGameMod/pack samples/IdleGameMod/screens --json
```

The first checks what the game plays by, the second the screens beside it. The second takes the game's own
screens pack too, because that is what the mod's styles and wordings are written over.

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

To see what the mod did to one definition, ask for it by ID over both pack lists: the field it patched is
printed with the pack, the file and the line it came from.

```
econ content def --id idle.screens:sell samples/IdleGame/pack samples/IdleGameScreens samples/IdleGameMod/pack samples/IdleGameMod/screens --json
```

## Play it with its screens

The game's own program takes a mod as a folder, and the option repeats, so both of the mod's packs are handed
to one run:

```
IdleGame.Run --mod samples/IdleGameMod/pack --mod samples/IdleGameMod/screens --screen idle.screens:market
```

The packs load after the game's own, because that is what this one says it needs, and the run reports the
screen it drew as a widget tree, so what the restyle and the wording did can be read without a window.

## Install it the way a player would

A player never types an option. The mod goes in a `mods` folder beside the game's program, one folder per mod,
and the game finds it the next time it starts: a folder named for the mod, holding this mod's two pack folders
side by side under the names they are committed as.

Both shapes work: a mod folder of several packs, as this one is, or a mod folder holding a `pack.json` of its
own when the mod is one pack. A mod the game cannot load leaves a message naming it and the game plays on
without it; a build with no `mods` folder plays exactly as it did before. The release build's own format note
has the whole convention.

## Make it your own

1. Copy this folder beside the game's own pack.
2. In `samples/IdleGameMod/pack/pack.json`, give it an ID nobody else uses and start its version at `1.0.0`,
   and do the same in `samples/IdleGameMod/screens/pack.json` if you are restyling or wording anything.
3. In `samples/IdleGameMod/pack/defs/changes.json`, put your own changes, with your own IDs under your pack's
   name, and in the two files under `samples/IdleGameMod/screens/defs` your own look and wording.
4. Run the checks above. Then play it.

A mod of files alone can go no further than the definitions a game declares. A mod that needs a rule of its
own carries code, which is trusted and runs with the game's own privileges; that is a different kind of mod,
and `samples/IdleGameCodeMod/README.md` is its example.
