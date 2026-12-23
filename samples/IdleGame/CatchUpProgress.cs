// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace IdleGame;

/// <summary>
/// How far a <see cref="CatchUp"/> has got: the ticks it has run of the ticks the game missed, and how many
/// slices it took to run them. A host reads this between slices to show the player what is left.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct CatchUpProgress(long TicksDone, long TicksMissed, int SlicesDone);
