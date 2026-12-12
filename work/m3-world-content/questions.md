# Questions for the owner

None parked. Every choice this goal leaves open falls under goal.md's *Agents decide*, and each is the first
acceptance criterion of the task that makes it, recorded in progress.md. Three choices were already made at
planning time, from the code read this session:

## A1 (T2, 2026-12-12): The defs database is optional on the world builder, so existing worlds build unchanged
**Question:** Must every caller that builds a world hand in a defs database, or may it stay optional?
**Options:** Required would change about 38 `new WorldBuilder` sites (13 in `src/` and `testmods/`, 25 across
24 test files) in one task, and goal.md's risk list says no committed hash trail may move; optional leaves
every world that needs no content building exactly as today, with the database added where it is used.
**Chosen:** Optional, with T2 deciding and recording what a world does when it is given none. The *Done when*
item asks that the builder take a database, not that every caller supply one.
**To change it later:** Making it required is a mechanical change across those sites plus whatever hash trails
and goldens it moves.

## A2 (T3, 2026-12-12): The new scenario format still reads the files written for the old one
**Question:** Does the scenario reader accept the previous format version once packs are added to the format?
**Options:** `ScenarioFile.CheckTheFormat` refuses anything but the current number today, so a new version
would refuse every committed scenario and every recording that holds one; goal.md's risk list requires older
files to keep reading as before, and `m2-replays` and `m2-snapshots` read scenario files.
**Chosen:** The reader accepts both the previous version and the new one, with a test on a previous-version
file, and a scenario that names no packs runs as today.
**To change it later:** Dropping the old version means every committed scenario, golden and recording that
holds one is rewritten.

## A3 (T8, 2026-12-12): The nightly benchmark job is left alone unless the evidence says otherwise
**Question:** Does the new bench scenario need a change to the nightly CI benchmark job to run there?
**Options:** The job runs `econ bench engine --against "$AGAINST" --json`, the whole suite, so a scenario added
to `EngineSuite` joins it with no workflow edit; editing `nightly.yml` anyway would be a change to an owner
file for no gain.
**Chosen:** T8 confirms the scenario appears in the job's output and changes `nightly.yml` only if it does
not, with the evidence either way in progress.md.
**To change it later:** Adding a step to the workflow is a one-line change with a reason in progress.md.
