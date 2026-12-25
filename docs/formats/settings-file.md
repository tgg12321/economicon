# The player settings file

The engine, the game and each mod declare the settings a player may change (a window mode, a display, an
interface scale, a language). What the player has each one set to lives in `settings.json` in their own folder
for that game: the roaming application-data folder on Windows, the application-support folder on macOS and the
XDG config home on Linux, each under the game's own name. The folder is created by the first save, never by
asking where it is.

The file holds the player's choices and nothing the simulation reads: two runs of one world whose settings
differ give the same state hash.

```json
{
  "formatVersion": 1,
  "settings": {
    "engine:interface-scale": 150,
    "engine:window-mode": "borderless"
  }
}
```

| Field | What it is |
|-------|------------|
| `formatVersion` | The version of this format. 1 today; raised when the shape of the file changes. |
| `settings` | One entry per setting, keyed by the setting's `pack:name` ID, in the order the run declared them. A whole-number setting is written as a number, a choice as the option's own name. |

A value is written as the kind the setting was declared as, so a reader needs nothing but the file to know
what it holds: `150` is a whole number, `"borderless"` is one of a declared list of options.

## What a run does with a file it cannot read

A bad file never stops the game. Every setting the run cannot read stands at its default, and the reason for
each goes to the log at warning level.

| What is wrong | What the run does |
|---------------|-------------------|
| No file yet | Every setting stands at its default. Nothing is logged. |
| Not JSON, cut short, or no `formatVersion` | Every setting stands at its default. |
| A `formatVersion` this build does not read | Every setting stands at its default: a file from a newer build is never guessed at. |
| A value outside the setting's range, or an option it does not have | That setting stands at its default; the rest of the file is read. |
| A value of the wrong kind (text where a number belongs) | The same. |
| An ID nothing in this run declared | Logged at information level and left for a run that declares it. A mod that is not loaded is not a damaged file. |

Where anything in the file could not be read, the file is copied to `settings.json.unreadable` beside it
before the next save overwrites it, so a player's own choices can still be looked at (or put back by hand).

## How a save reaches the disk

A set never touches a file on the thread that made it: it marks the registry changed, and the run hands every
change made since the last save over as one file, which a thread of its own writes. Several settings changed
together are therefore written once.

The bytes are written as `settings.json.writing` and renamed over `settings.json`. The rename is the one step
that publishes a save, so a run that stops in the middle of one leaves the file that was there whole, and a
half-written `settings.json.writing` a crash left behind is never read.
