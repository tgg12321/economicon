// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace IdleGame;

/// <summary>
/// What one standing order tells the game: whether a good is to be sold into the market every tick from now
/// on. Marked the way a pack marks its own payloads, so the build writes its reader and writer
/// (<see cref="ByteFormatAttribute"/>).
/// </summary>
/// <param name="Good">
/// The good the order is about, as the row the load numbers it: the goods of the content in slot order,
/// which the content fingerprint of a save or a replay pins along with the packs that named them.
/// </param>
/// <param name="On">Whether the good sells itself each tick, or waits for the player to sell it.</param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct StandingOrder(int Good, bool On);
