# Questions for the owner

Nothing is waiting on the owner. Planning parked no question: every open choice this goal leaves is an
implementation choice an agent makes with evidence (goal.md, *Agents decide*), and goal.md says to take the
recommended option and log it here as an assumption headed "Owner review:".

Assumptions appear below as `A<n>` entries as the work makes them. The one the plan already expects is the
compressed format and its decoder (T5): if it adopts a package goal.md does not name, that entry carries the
package, its licence and the evidence.

## A1 (T2, 2026-12-24): A sound in a pack states its loudness, speed and looping every time
**Question:** Should a sound's loudness, speed and looping be fields a pack may leave out, with the engine
filling in a default, or fields every sound states?

**Options:**
- **Every sound states them** (taken). A def file in this engine holds no optional number: the binder takes a
  field that is `required` or of a nullable reference type, and refuses a nullable value type outright
  (src/Economicon.Content/DefFieldType.cs:64-90, src/Economicon.Content/DefTypeRegistry.cs:166). The engine's
  other defs are the same shape: `MaterialDef`'s shader, colour and opacity are all required and only its
  texture, a string, is optional (src/Economicon.Render/MaterialDef.cs:8-21). A pack that wants defaults
  writes one sound def with the plain values and gives the rest a `parent`, which is what the content system's
  own inheritance is for.
- **Teach the binder optional numbers.** Unwrapping `Nullable<T>` in `DefFieldType.KindOfOneValue` would
  probably be a few lines, but it lands in `Economicon.Content`, a simulation-tier project, and brings
  questions this goal has no need to answer: what an absent field does to the content fingerprint, and what
  `patch` and `remove` mean for one. That is a change to the def system, not to sound.

**Chosen:** every sound states its loudness, speed and looping. It is what the def system already does, it
costs a modder three short fields on a def they are writing anyway, and nothing about it is hard to undo.

**To change it later:** making the three fields optional is a change in the content project plus a one-line
change here; defs already written would keep working, because a field that is there is read the same way.
