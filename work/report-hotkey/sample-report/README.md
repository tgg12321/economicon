# The sample's own moment report (T9)

The bundle the visible sample wrote when it was asked to report a moment of itself, kept here whole so the
goal's summary can link one real report rather than describe one. Written on 2026-12-26 by

```
dotnet run --project samples/SampleScene.Run -c Release -- --capture tmp/t9/hand/base/scene.png \
  --seed 1 --tick 5 --size 640x360 --variant base --reports tmp/t9/hand/base/reports \
  --report-a-moment "the figures stood in a row and the ground went dark"
```

| File | What it is |
|------|------------|
| `moment.json` | the manifest, as the report wrote it |
| `picture.png` | the window the moment was taken of |
| `save.esav` | the copy of the run's world, 790 bytes |
| `log.jsonl` | the 13 lines the run had kept when the key was pressed |
| `the-window-the-run-captured.png` | not part of the bundle: the sample's own capture of the same run, after the box was typed into, kept to show the flow the key starts |

## What the picture shows

Two columns of the scene's eight figures, each a stack of grey, red, blue, green, yellow and blue cells, in
the top left of a 640 by 360 dark window, with the tick `5` drawn small in the bottom left corner. No note
box: the picture is the window as it stood before the box opened, which is the moment the owner meant to
keep. `the-window-the-run-captured.png` is the same run a few frames later and shows the rest of the flow -
the box over the scene with the note in its field, `SUBMIT` and `CANCEL` under it, and the line "your report
is in ..." standing where the box says where the bundle went.

## What the restored state holds

`save.esav` restores into a world built of the sample's own module: it comes back standing at tick 6, the
tick the manifest's `save.tick` names (one past the publication tick 5 the picture shows, which
`ticksAfterThePicture` records), and holding the scene's eight figures. The save's head names the seven packs
the run loaded, in load order with their versions, so a reader who brings other packs is refused by the save
itself. `tests/SampleScene.Control.Tests/SampleSceneMomentTests.cs` asserts all of that against a bundle it
writes the same way.

The engine's own `econ run --load` cannot restore this save, because the module it names is the sample's and
not one the engine CLI builds; asked to anyway it answers

```
The save is not of this world's modules: 'sample:scene' 1.0.0 is in the save and not in this world;
'diag:load' 1.0.0 is in this world and not in the save.
```

which is the refusal `docs/formats/moment-report-file.md` documents for a reader who has not brought what the
state was made of. A game's own save is restored by a program that carries the game's modules.

## What the log kept

Thirteen lines, from "The sample opened its packs for the base scene" to the report's own
"a moment report is being collected: moment-...". Paths in them are written with `<home>` in place of the
owner's home folder, which is the manifest's own rule for private text.
