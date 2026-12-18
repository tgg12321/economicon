// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// What a scenario's world is built from, once its packs have been read without a fault: the defs they hold
/// and the rules compiled from them. The two travel together because a world needs both, and a rule carries
/// the pack, file and line it was written on so a failure in a running world can name them.
/// </summary>
/// <param name="Defs">The database the world reads.</param>
/// <param name="Rules">The rules compiled from those defs, which the world's systems work out each tick.</param>
internal readonly record struct ScenarioWorldContent(DefDatabase Defs, CompiledRules Rules);
