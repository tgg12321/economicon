---
paths:
  - "src/**/*.cs"
---

# Visibility: an agent can see whatever a developer can

Claude builds and debugs this engine and its games mostly without a human watching, so everything must be
inspectable without a window (design doc, principle 7 and section 9). A feature whose state an agent cannot
inspect is unfinished.

- **New state is queryable.** A new store, component, def type or metric shows up in state queries
  (`econ inspect`, the control API) with no extra work per feature; if it doesn't, fix the registration, don't
  add a one-off dump.
- **New capability is reachable from the CLI or the control API**, with `--json` output and a documented exit
  code. Nothing is doable only by clicking.
- **Grids can be pictures.** A grid store works with field images, so map-like state can be looked at.
- **Screens are data.** A UI screen can be read as a widget tree and driven by widget ID. Give widgets stable
  IDs.
- **Output is bounded.** Compact by default, with a limit, a total and a way to page. Never print a whole store.
- **Errors say where.** World, tick, system, entity, and the pack and file for content, in a structured form.
- **Use it.** Before calling a task done, look at the result through these tools and say what you looked at.
