// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace IdleGame;

/// <summary>
/// What one planted fault tells the game: which good's price to put outside the band its def gives it, so
/// that the rule holding every price inside its band breaks on that tick. Marked the way a pack marks its
/// own payloads, so the build writes its reader and writer (<see cref="ByteFormatAttribute"/>).
/// </summary>
/// <param name="Good">
/// The good to break the price of, as the row the load numbers it: the goods of the content in slot order,
/// which the content fingerprint of a save or a replay pins along with the packs that named them.
/// </param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct PlantedFault(int Good);
