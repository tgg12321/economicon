# Data rules that change a running world: registered values bound to stores, modifiers and conditions, effects within declared writes, run-time failure reports, the data mod's hash trail and the modifier bench

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-17, drafted from the approved epic's Breakdown (child 9); approved by the owner 2026-12-17
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Data rules that change a running world
**Summary:** Rules in content files can read and change a running world's values. Mods can change formulas, combine changes to numbers, and set conditions for effects. A broken calculation tells you where it failed while the world keeps running.
**You'll get:**
- Mods whose rules change what happens in a running world
- The same results on Windows, Linux and Mac
- Errors naming the mod, file and line while the world keeps running
- Combined changes to numbers with no memory allocated each tick

## Why
The epic's first rules layer needs rules to act on world state, not only evaluate against constants or a
test double. `m3-rules-compile` supplies the parser, type checker, compiled form, public value catalogue and
zero-allocation batch evaluator in `Economicon.Content`. `m3-world-content` supplies worlds built from
loaded packs, immutable shared defs and def-type registration through `IModule`.

This child binds the existing value-access interface in `Economicon.Sim`, lets modules register what rules
may read and write, and completes the epic's modifiers, conditions and effects. Its proof is the sample data
mod changing a running world's hash trail, with the same trail on all three operating systems.

## Done when
The two direct prerequisites, `m3-rules-compile` and `m3-world-content`, are on `main`. This goal also uses
`m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities` and `m1-ci-hash-compare`, as named in the epic.

- [ ] **Values bound to the world.** `Economicon.Sim` binds the existing Content value-access interface to
      stores and the evaluating system's context. Modules register readable and writable values through
      `IModule`, stating which modifier combining each value accepts. Rules use those registrations through
      the public API; the compiler and evaluator remain independent of `World`.
- [ ] **Modifiers.** Registered values accept add and multiply modifiers as their registration permits.
      Combining produces `(base + sum of adds) × product of multipliers`. Each list is taken in a fixed,
      documented order independent of thread count. Tests pin that order, including cases where changing
      multiplication order would change `Fixed64` rounding.
- [ ] **Conditions and effects.** Conditions gate modifiers and effects. Set and add effects apply only to
      values registered as writable, through the evaluating system and within its declared writes. Tests
      show the gated and ungated results and that effects cannot bypass declared writes or mutate state
      outside a tick.
- [ ] **Run-time failures.** Overflow and division by zero abandon the failing evaluation without wrapping
      or crashing the world. The failure is logged with tick, system, pack, file and line; the evaluating
      system decides what follows. Tests show the world keeps ticking and the failure is handled the same
      way on every peer. JSON visibility is bounded, with a total and paging as required by the epic.
- [ ] **A data mod changes the world.** Loaded through the same public pack path as the base pack, the sample
      data mod patches a formula in a base def, adds a modifier, and adds a def whose condition and effect a
      base system evaluates. Tests show those changes reach world state and change its hash trail.
      No engine file, test helper or base-pack file names the data mod.
- [ ] **A module can expose values.** TestMod registers one value rules can read and one they can write
      through `IModule`; a data rule uses both. The proof uses the public API alone, with no engine file
      naming TestMod.
- [ ] **The same trail on every operating system.** CI runs the data-mod rules proof on Windows x64,
      Linux x64 and macOS ARM64, and the hash comparison fails unless their trails match. The proof also
      establishes that adding the data mod changes the trail from the base-only run.
- [ ] **The modifier budget.** `econ bench` includes `modifier-load` as specified in *Performance*. On the
      owner's PC in Release it exits 0 within budget, with a first stored baseline for that PC. After
      warm-up, rule evaluation and modifier combining allocate exactly zero bytes per tick; a fast test
      using the `Economicon.Testing` helper proves this at a small size. Measurements are recorded in
      progress.md.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here and in `../tradegame-game` built against this
      worktree, with no file in that repo changed. CI is green: Windows x64, Linux x64, macOS ARM64,
      NativeAOT and the cross-machine hash comparison.

## Scope
**In:**
- Binding Content's existing value-access interface to stores and system context in `Economicon.Sim`.
- Readable and writable value registration through `IModule`, including accepted modifier combining.
- Add and multiply modifiers, combined in a fixed order.
- Conditions gating modifiers and effects.
- Set and add effects applied by the evaluating system within its declared writes.
- Run-time failure logging while the world keeps running.
- The sample data mod and TestMod proofs above.
- The data-mod rules scenario in the cross-OS hash comparison.
- `modifier-load`, zero-allocation checks and its first baseline.

**Out:**
- New rule operators, functions, value types or effect kinds.
- A script interpreter, rules defining their own triggers or new systems, or systems with a tick interval.
- Per-entity variables for data-only mods.
- Loading C# mod code, a mod SDK or system-time attribution to packs (M6).
- Hot reload, changed-pack save loading and the milestone-wide acceptance work, owned by their sibling goals.
- Real game content, names, mechanics or balance.
- Any change to `tradegame-game`.

## Decisions already made
- **The split between Content and Sim** (epic): parsing, type checking, compiling and evaluating stay in
  `Economicon.Content` against its abstract value-access interface. `Economicon.Sim` binds that interface
  to stores and the system's context.
- **Rules are compiled at load and evaluated in tier L.** This child uses the compiler and evaluator
  already delivered by `m3-rules-compile`.
- **Modifier arithmetic** (epic): `(base + sum of adds) × product of multipliers`, with each list taken in
  a fixed order independent of thread count. A module states which combining a value accepts.
- **Conditions gate modifiers and effects.** The only effect kinds are set and add on registered writable
  values.
- **Effects belong to the evaluating system.** They stay within its declared writes, and state changes
  only in a tick.
- **Failure abandons that evaluation**, never wraps and never crashes the world. It is logged, and the
  evaluating system decides what follows; peers must do so identically.
- **Rule evaluation time counts to its evaluating system.** Attribution to a pack waits for code packs.
- **Defs remain immutable shared inputs**, covered by the content fingerprint rather than snapshots or the
  state hash. This goal proves the state changes produced by rules through the world's hash trail.
- **Sample content stays synthetic**, with no game meaning.
- **No new package is approved by this goal.**

## Approach
0. **Blocking rule.**
   - The epic starts this child after `m3-rules-compile` and `m3-world-content` reach `main`; both have
     delivered the foundations described in their summaries.
   - The cross-OS proof uses `m1-ci-hash-compare`.
   - During implementation, a task needing another child's work first incorporates `origin/main` through
     the normal workflow. If the work is absent, mark it blocked “waits on `<child>` reaching main” and
     plan it after work with no missing dependency.
1. **Registration and binding:** examine the existing catalogue, batch evaluator and system-context
   contracts; record the implementation choices and resolve the planner questions below.
2. **Modifiers:** implement the accepted combining and fixed order; measure `modifier-load` early.
3. **Conditions:** gate modifier and effect evaluation.
4. **Effects:** apply set and add through registered writable values within declared system writes.
5. **Failures and visibility:** connect evaluation failures to tick/system/source reports while the world
   keeps running.
6. **Mod proofs:** the sample data mod's formula, modifier and conditional effect; TestMod's readable and
   writable values.
7. **Cross-machine proof and performance:** compare the scenario's trails, finish zero-allocation checks,
   record the new baseline and run the gates.

About 7 tasks; the planner sets the final split without adding scope.

**Rejected by the epic's constraints:**
- **A separate rule engine in Sim.** Content already owns compilation and evaluation; Sim supplies binding.
- **Effects outside the evaluating system's declared writes.** State still changes only through the
  existing tick discipline.
- **Thread-dependent modifier order.** `Fixed64` multiplication rounds, so order affects the result.
- **Growing the language for hypothetical consumers.** More rules require a consumer and an
  owner-approved goal.

## Performance
| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `modifier-load`: 100,000 values with 8 modifiers each combined per tick, 1 thread | median ≤ 3 ms, 0 bytes | epic Performance row 9; time provisional, zero allocation from the tick-path requirement |

Measure early on the owner's PC in Release through `econ bench`. A met budget stands and may be tightened,
never loosened. A miss is recorded with measurements and parked for the owner while independent work goes
on; measurements taken under competing lane load are repeated once the PC is quieter before a miss counts.

Rule evaluation and modifier combining allocate exactly zero bytes per tick after warm-up. Use the existing
`Economicon.Testing` helper for a small fast allocation proof; place full-size performance work in the
appropriate slow tier. Commit the new scenario's first baseline without re-recording existing baselines.
The summary records the full gate's time before and after this goal.

## Moddability
A data mod patches formulas, conditions, modifiers and effects and adds defs carrying them. A C# module
registers the values rules may read or write and the modifier combining each value accepts. The base pack
and mods use the same path.

The concrete proof is the epic's required sample data mod: a patched base formula, an added modifier and
an added def with a condition and effect evaluated by a base system. TestMod separately proves that a rule
can use its registered readable and writable values. Record `git grep` evidence in the summary showing no
engine file names either mod and no test helper or base-pack file names the data mod.

## Visibility
A rule that fails at run time through overflow or division by zero is logged with tick, system, pack, file
and line while the world keeps running. JSON output is bounded, with a total and paging. The planner chooses
the existing reporting surface and output shape; this goal does not prescribe another command.

Compiled-rule printing and load-time rule errors already belong to `m3-rules-compile`; preserve their
source positions through world binding.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the Sim binding of the existing value-access interface and its use of stores and system context;
- the implementation of registration through `IModule`, using the existing catalogue;
- the fixed order of modifiers, explicitly delegated by the epic;
- CLI sub-options and output shapes beyond the required failure fields, total and paging;
- internal names, file layout and task split.

Choices the epic leaves unspecified remain open until the planner researches and records them. These
include:
- how modifiers reach the values they affect and how filtered rows map to the batch evaluator's contiguous
  columns;
- the evaluation sequence when modifiers and effects act on the same registered value;
- the ordering of multiple applicable effects;
- how the existing context enforces declared writes for rule effects;
- which existing report carries bounded run-time failures and how repeated failures are represented.

These are technical questions, not settled semantics in this draft. Escalate any answer that introduces
game design or a significant trade-off costly to change later.

**Owner decides (park in questions.md; a big trade-off is decided and logged as an Owner review assumption instead):**
- loosening any budget or re-recording an existing baseline;
- any package or process-file change;
- anything that weakens a check;
- any departure from the design or the approved epic;
- any growth of the rules layer without a consumer;
- any game-design or creative content.

## Owner files this goal may change
Expected changes for review, subject to the repository's protected-path rules:
- `src/**/PublicAPI.*.txt`: declare value registration and world binding APIs required by this child.
- `benchmarks/baselines.jsonl`: the first baseline of `modifier-load` for the owner's PC only.
- `.verified.*`: failure-report output where the existing reporting surface uses golden files.
- `.github/workflows/*.yml`: include the rules scenario in the cross-machine hash comparison, as the epic
  anticipates. Do not remove an existing step or allow one to fail.

Any process-file change remains an owner decision under the epic.

## Dependencies and blocked work
- **Direct prerequisites on `main`:** `m3-rules-compile` and `m3-world-content`.
- **M1 foundations:** `m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities` and
  `m1-ci-hash-compare`.
- **M2:** no additional dependency beyond those already supplied through the prerequisites.
- **Waiting on this goal:** `m3-acceptance`'s proof of the completed first rules layer.

The prerequisite summaries describe working foundations. Their follow-ups are context for planning,
not additional acceptance items for this child.

## Risks and unknowns
- **Rounding and modifier order.** Multiplication order changes `Fixed64` results. Document the chosen
  order and pin it with tests and the cross-machine trail.
- **Filtered values and batch layout.** The compiler summary notes that `IRuleValues.Column` requires
  contiguous rows. The planner must resolve how world binding supplies those rows without per-tick
  allocation.
- **Write boundaries.** Registered writable values must preserve the scheduler's declared-write contract.
  The binding must enforce that contract rather than introduce another mutation path.
- **Failure context.** The evaluator already returns a failure and source position. World binding must add
  tick and system without losing the original pack, file or line, while keeping tick paths allocation-free.
- **Unspecified sequencing.** The epic fixes modifier arithmetic but does not settle every interaction
  between effects and modified values. Resolve the technical questions above before implementation;
  do not invent mechanics to fill the gaps.
- **Scope growth.** Existing compiler follow-ups, additional operators and hypothetical game needs are
  outside this child.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green here and in `../tradegame-game`, with no game-repo file changed.
2. Run the sample rules scenario using the exact command recorded in the summary: the data mod changes
   world state and its hash trail from the base-only run.
3. Run the failure proof recorded in the summary: the report names tick, system, pack, file and line, and
   the world continues ticking.
4. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`:
   exit 0, `modifier-load` at median ≤ 3 ms and 0 bytes, with its first baseline.
5. GitHub Actions: all required jobs green, with the data-mod rules trail matching across Windows x64,
   Linux x64 and macOS ARM64.
6. Read the summary's TestMod proof and the recorded implementation decisions.
