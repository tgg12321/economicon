# Questions for the owner

No question is parked: nothing in this goal is a creative choice or a guardrail. The assumptions below are the
agent's to take, and the owner may reverse any of them.

## A1 (T7, 2026-12-22): The mod's own pack file is copied as it is, not written by the build
**Question:** Who writes the pack's declaration file, given that the goal running beside this one owns its
fields?
**Options:** (a) The build writes the manifest and fills in the assemblies it produced — the modder has one
less file to keep, but `m6-mod-loader` owns the manifest's fields and is not merged, so this goal would either
guess the field names or wait for it. (b) The build copies the modder's own manifest into the pack folder
unchanged and lays the assemblies out beside it; nothing here reads or writes a manifest field.
**Chosen:** (b). The orchestrator note (progress.md) says to follow `main` and leave the manifest to
`m6-mod-loader`, and goal.md asks only that `econ content validate` accept the folder, which it does for a
manifest the modder wrote. No task is blocked on the other goal this way.
**To change it later:** the pack layout target gains a step that writes the assembly fields once the loader's
field names are on `main`; the layout itself and its test are unaffected.
