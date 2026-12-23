// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace IdleGame.Tests;

/// <summary>
/// A load of the game's content as a host hands it to a world: the defs and the rules compiled with them,
/// which an upgrade's effects are part of.
/// </summary>
/// <param name="Defs">Every def the load read, numbered as the packs' order numbers them.</param>
/// <param name="Rules">The rules and effects the load compiled, against the game's registered values.</param>
internal readonly record struct GameContent(DefDatabase Defs, CompiledRules Rules);
