// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace TestMod;

/// <summary>
/// What the stand-in mod tells the rest of the world when crates go down a lane: the lane and how many. A
/// sim event's payload holds no reference, so another pack reads it in the same tick knowing nothing but the
/// event type's ID, and the host reads it when the tick closes.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Dispatched(int Lane, long Crates);
