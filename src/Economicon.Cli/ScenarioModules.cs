// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The catalog a scenario's run is built from, with the modules its packs brought, and what reading that code
/// cost in nanoseconds. Zero where the scenario names no pack: nothing was loaded. The cost is reported and
/// not judged - loading happens once, before a run ticks, so no budget stands over it
/// (work/m6-mod-loader/goal.md, Performance).
/// </summary>
internal readonly record struct ScenarioModules(ModuleCatalog Catalog, long LoadNanoseconds);
