# Progress

## 2026-12-21 UTC - Planned 8 tasks

Base f8196d49 includes all start dependencies, including m4-frame-pacing.
The previous full engine gate on equivalent code was GREEN in 872.6 s
(work/m4-frame-pacing/progress.md, 3ad19e0e). Mesh PR 61 is independent
and not merged. Keep registration and suite tests compatible if it lands.
The published reader in Sim and the session builder shown in OnePlayerSession
remain the boundaries. ActionCommands already accepts a submission delegate.
Use renderer submission and completion IDs separately. Resolve SDL ownership
before window work, then isolate session mutation before adding subscriptions,
pause and player orders. The benchmark must time the real response completion.
Use the agent job and small GPU tests. No baseline replacement is planned.
