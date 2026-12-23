// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace IdleGame;

/// <summary>
/// What one sale tells the game: how much of which good to sell into the market at its price of the moment.
/// Marked the way a pack marks its own payloads, so the build writes its reader and writer
/// (<see cref="ByteFormatAttribute"/>).
/// </summary>
/// <param name="Good">
/// The good to sell, as the row the load numbers it: the goods of the content in slot order, which the
/// content fingerprint of a save or a replay pins along with the packs that named them.
/// </param>
/// <param name="Count">How many units to sell; the sale is refused for anything under one.</param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct Sale(int Good, long Count);
