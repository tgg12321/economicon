---
paths:
  - "src/**/*.cs"
---

# Moddability: the base game is the first mod

Every game on this engine is meant to be deeply moddable (design doc, principle 3). A feature a mod cannot reach
is unfinished. Build each feature so the game's own content goes through the path a mod would use.

**Content lives in data, not code**
- C# holds mechanisms (how a market clears); data holds instances (which goods exist, what they cost). Anything
  a modder would want to change is a def, a tunable or a content file: goods, recipes, buildings, balance
  numbers, names, text, UI layout, art references.
- No closed sets of content: no `enum`, `switch` or hard-coded list over things a mod could add. Use def types
  and registries, and refer to content by ID.
- Where the content system for something doesn't exist yet, still pass content in from outside the mechanism
  (parameters, defs), so it can move into a pack without a rewrite.

**One path for the game and for mods**
- The game's own content is a pack, loaded exactly as a mod is. No built-in shortcut a mod can't use: if the
  base game needs a capability, mods get it too.
- Game logic registers its stores, systems, commands, events and UI through the public module API. Game code
  never reaches into engine internals.
- A new kind of content supports add, patch, replace and remove from the day it exists, through the content
  database, not through its own loader.

**Stable, namespaced identity**
- Everything loadable has a string ID of the form `pack:name`, resolved to dense integers at load. A dense
  integer means nothing outside the run that assigned it: whatever is written out (saves, replays, logs, CLI
  output) carries the string ID, or the table that maps the integers back to string IDs. Display names are never
  compared.

**Mod input is untrusted external data**
- Validate at load and report the pack, file and line. A bad mod fails loudly at load; it never crashes a
  running sim and is never silently ignored.
- The pack list and versions are part of the content fingerprint, so saves, replays and sessions know which
  mods they need.

**Not a licence for hooks**
- Moddability comes from data and from registries that already exist. Don't add callbacks, events, interfaces
  or options "for modders" without a consumer; the code-quality rule still applies. If the base game reaches a
  feature only through the public path, mods can reach it too.

**Prove it**
- A feature that adds content or behavior gets a mod test: a small test pack that adds or patches one thing,
  and a test showing the feature honours it.
