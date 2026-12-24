# Questions for the owner

Nothing is waiting on you. The entries below are decisions that were taken and carried on with, for you to
review at the end.

## A1 (planning, 2026-12-24): Owner review: the tools are an assembly of their own that the game's program adds

**Question:** Where do the in-game developer tools live, and who reaches whom - given that the game host must
never depend on them and a release build must not load them at all?

**Options:**
- A new `Economicon.DevTools` that references the UI, the renderer, the platform and the game host, with the
  host referencing nothing of it; the game's own program adds the tools to the host it already built. This is
  the epic's section 3 proposal. A release program leaves the line out and the assembly is never loaded, which
  is what the goal's first *Done when* item asks for. Costs the game's program three or four lines, and every
  seam the tools need has to be public API on the host.
- The tools inside `Economicon.UI`. Nothing new to compose, but `Economicon.UI` is referenced by every
  presentation assembly and by the sample's release build, so a release build would load the tools' code and
  the *Done when* item could not be met.
- The host owns the tools and switches them on itself. The game's program needs no line at all, but then
  `Economicon.Host` references `Economicon.DevTools`, every game that uses the host carries the tools into its
  release build, and the dependency runs the wrong way for the epic's layering.

**Chosen:** the separate `Economicon.DevTools` the epic proposed, added by the game's program. It is the only
option under which a release build loads neither the assembly nor the key, and it keeps the one-way layering
the epic's section 3 sets out.

**To change it later:** the project's own references, the two or three lines each composing program uses to
add the tools, the architecture test that pins the direction of those references, and the public API the host
declares for the seams the tools use. T2 sets the project up and the architecture test with it, so the shape
is proved before any tool is built on it.

## A2 (planning, 2026-12-24): Owner review: the registry is built headless, with the control API moved onto it

**Question:** The console and the control API must run the same entries. Does the registry live on the
headless side, with the control API's methods moved onto it, or does it live with the tools and reach the
control API's table from there?

**Options:**
- Headless, beside the control API's own method type, with the control API's table built out of the registry.
  One list for both front ends, and the registry, a module's console commands and every test over them need no
  graphics at all, so most of this goal can be built and proved before the screens exist. The risk the goal
  names is here: moving the control API onto the registry must not change any existing method's name or
  answer.
- With the tools, in `Economicon.DevTools`, reading the control API's table as it stands. Nothing existing
  moves, so the risk disappears, but the registry then needs the UI assembly to exist before a module's
  console command can be tested at all, and the control API would not run a module's command, which the goal's
  second *Done when* item requires.

**Chosen:** headless, with the control API's methods moved onto it. The goal's *Approach* names this order
("registry first, headless, with the control API moved onto it"), and it is the only option under which the
control API runs a module's console command.

**To change it later:** the registry's own place and the control API's table, plus whatever composes them in
`econ serve` and in a windowed host. The existing methods' tests stay exactly as they are and are the guard
on the move, so a mistake shows as a red test rather than as a changed answer.
