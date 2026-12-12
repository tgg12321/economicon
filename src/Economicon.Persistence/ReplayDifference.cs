// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Persistence;

/// <summary>
/// The first checkpoint a playback reached a different state hash at: the tick, the hash the recording holds
/// for it and the hash the playback computed. A playback stops there, since every later tick follows from a
/// state that has already drifted.
/// </summary>
/// <param name="Tick">The checkpoint tick whose hashes differ.</param>
/// <param name="Recorded">The hash the recording holds for that tick.</param>
/// <param name="Played">The hash the playback reached at that tick.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ReplayDifference(long Tick, ulong Recorded, ulong Played);
