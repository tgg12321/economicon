// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One assembly a manifest says its pack carries, as a player's mod screen and this tool show it: the path
/// inside the pack and which half of the engine it runs in.
/// </summary>
/// <param name="Path">The path to the assembly inside the pack.</param>
/// <param name="Runs">
/// The half of the engine it runs in, under the word a manifest writes for it, which a tool reading this
/// output matches on.
/// </param>
internal sealed record AssemblyListed(string Path, string Runs);
