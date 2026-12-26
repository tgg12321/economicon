// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace IdleGame;

/// <summary>
/// Where one player's commands go. A game on one machine sends them straight into its world; a peer of a
/// shared game sends them to its session, which numbers them, times them and hands every peer the same turn.
/// <see cref="PlayerControls"/> writes the payload and knows nothing else about either.
/// </summary>
/// <param name="type">The command type, as the game's module registered it.</param>
/// <param name="playerSlot">The slot the command comes from.</param>
/// <param name="payload">The command's input, as that input's own byte format wrote it.</param>
public delegate void PlayerCommandSink(NamespacedId type, int playerSlot, ReadOnlySpan<byte> payload);
