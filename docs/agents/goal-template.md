# Goal template

Every goal agents work on is a `work/<goal-name>/goal.md` written from this template with the owner, using the
`new-goal` skill. The size decides which sections are required. A goal is only worked once its status is
**approved**, and only the owner can approve writing or changing it.

| Size | Typical scope | Required sections |
|------|---------------|-------------------|
| **tweak** | One behavior, a fix, a tuning change; hours of agent work | For the owner, Why, Done when, Scope |
| **feature** | A coherent capability; one to a few days of agent work | All sections except Breakdown |
| **epic** | A milestone or system; too big to verify as one unit | For the owner (with Parts), Why, Done when, Scope, Performance, Moddability, Breakdown. Each child is its own feature or tweak goal |

---

```markdown
# <Title: what will exist or be true when this is done>

- **Status:** draft | approved
- **Size:** tweak | feature | epic
- **Created:** <YYYY-MM-DD> with the owner
- **Parent:** <epic goal name, if this is a child goal>
- **Repo:** economicon | tradegame-game

## For the owner
<The owner layer, in plain words for the owner (workflow doc, *Write for the owner*: no codes, ids, file or
code names, design references or jargon).>
**Name:** <what this gives the game, the engine or the owner; at most 40 characters>
**Summary:** <2 to 3 sentences, at most 280 characters: what this gives him or the games, and why it matters>
**You'll get:**
- <2 to 4 bullets, at most 80 characters each: outcomes he can recognise>
**Parts:** <epics only: every Breakdown child, in order, with a plain name of at most 40 characters>
- `<child-goal-name>`: <plain name>

## Why
<The problem or opportunity in two to five sentences: what is missing or wrong today, who or what it serves,
and why now. Link the design section it implements, if any.>

## Done when
<A checklist. Every item is observable and checkable by a test, a CLI command, a number, or a screenshot.
These are the acceptance criteria agents plan against and the adversary judges against.>
- [ ] <e.g. `econ run scenarios/smoke.json` exits 0 and report.json lists the per-system tick times>
- [ ] <e.g. the same seed gives the same state hash with 1, 2, 8 and 32 worker threads>
- [ ] <e.g. a 64-world sweep finishes in under 10 s on the owner's machine>

## Scope
**In:** <what this goal covers>
**Out:** <explicitly not part of this goal, including tempting extensions; each one can become a later goal>

## Decisions already made
<Constraints agents must follow: design doc sections, API shape, determinism tier, data formats, libraries,
performance budgets. Each with a one-line reason.>

## Approach
<The approach chosen during brainstorming and why it beat the alternatives (one or two lines each).
Feature and epic only.>

## Performance
<The budget for what this goal adds, as numbers on a named scenario: tick or frame time (median, 99th
percentile, maximum), zero allocations per tick or frame, load or save time, and the world size they hold at.
At least one "Done when" item proves it. If the goal touches nothing that runs per tick, per frame, or at load
or save, write "Not applicable: <reason>". Feature and epic only.>

## Moddability
<How a mod reaches what this goal adds: which parts are data (defs, tunables, content files), which IDs and
registries they use, and what a mod can add, patch, replace or remove. At least one "Done when" item proves it
with a test pack. If nothing here is moddable (build, CI, internal tooling), write "Not applicable: <reason>".
Feature and epic only.>

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** <every implementation choice that carries no
significant trade-off (see *Stop for the owner*): e.g. algorithms, exact rounding rules, which helper
functions to include, internal naming, file layout, test structure>
**Owner decides (park in questions.md):** <only what passes the bar in the workflow doc, *Stop for the
owner*: e.g. a game-design choice the goal leaves open; a significant trade-off in performance, portability,
moddability, multiplayer and determinism, or how the engine works for players, game makers or modders, that
is costly to change later; a changed budget>

## Owner files this goal may change
<The owner-controlled files (the engine's `quality/protected-paths.txt`) agents may edit for this goal, one per
line with the purpose. The guard hook and `check.ps1` allow exactly these on this goal's branch; any other
owner-controlled file is parked as a question. `*` matches within one folder, `**` across folders, and a
leading `**/` any folder including none. Only top-level bullets directly under this heading count. Hooks,
scripts, agent guidance, licensing, goal statements and the guard's own two lists
(`quality/protected-paths.txt`, `quality/approved-exceptions.txt`) cannot be granted, even by a wider pattern
such as `quality/**`. A granted file may gain lines the goal needs; removing or switching off an existing
setting, package version or CI step still needs the owner. Leave the section out if the goal needs none. An epic grants nothing itself: its children do.>
- `<e.g. quality/Packages.props>`: <e.g. add the logging package the research picks>
- `<e.g. src/Economicon.Core/PublicAPI.*.txt>`: <e.g. declare the new public API>

## Risks and unknowns
<What might not work, and how the plan should find out early (e.g. "spike: SDL_gpu compute from C#, first
task"). Feature and epic only.>

## How the owner will check it
<The commands or steps the owner will run to see it working, e.g. `pwsh scripts/check.ps1 -Full`,
`econ sweep scenarios/x.json --seeds 1..64`, a screenshot path.>

## Breakdown (epic only)
<Child goals in order, each one line: name, size, what it delivers, what it depends on. Each child gets its
own goal.md through the new-goal skill before it is worked.>
1. `<child-goal-name>` (feature): <delivers ...>; depends on —
```

---

## What makes a goal concrete enough

The `new-goal` skill checks every goal against these before it can be approved:

1. **Every "Done when" item is checkable** by a test, command, number or artifact. Words like *robust*,
   *fast*, *clean*, *flexible*, *good*, *better*, *support* need a number or an observable behavior instead.
2. **Scope has an Out list.** If nothing is excluded, the goal isn't bounded.
3. **No unresolved decisions hide in the text.** Every "maybe", "TBD", "or" between options, and every open
   question is either settled, moved to *Owner decides*, or given a default in *Agents decide*.
4. **It fits its size.** A tweak touches one behavior. A feature can be verified as a whole. Anything with more
   than about 8 "Done when" items, or several independent capabilities, is an epic and gets a Breakdown.
5. **The owner can check it** in a few minutes using *How the owner will check it*.
6. **It is consistent with the design doc** (or says which section it changes, which is an owner decision).
7. **It states its performance budget** (feature and epic): the Performance section gives numbers on a named
   scenario and world size, and a "Done when" item proves them; or it says why the goal has no budget.
8. **It says how a mod reaches it** (feature and epic): the Moddability section names the data, IDs and mod
   operations, and a "Done when" item proves them with a test pack; or it says why nothing in the goal is
   moddable.
9. **It grants the owner files it needs** (tweak and feature): every owner-controlled file the work must change
   (CI, build and quality settings, packages, golden files, declared public API files) is listed under *Owner files this goal may change*
   with its purpose, so an unattended run does not stall on it.
10. **It leaves no creative decision to agents**: every game-design or creative choice the work depends on is
    stated in the goal or listed under *Owner decides*.
11. **It asks the owner only what is his**: *Owner decides* holds creative choices, significant trade-offs
    (in performance, portability, moddability, multiplayer and determinism, or how the engine works for
    players, game makers or modders) that are costly to change later, and the guardrails (budgets, packages, owner files, weakened checks,
    departures from the design). Implementation choices are under *Agents decide*.
12. **The owner can read it**: every field under *For the owner* is plain language within its limit, with no
    codes, ids, file or code names or design references (workflow doc, *Write for the owner*).
