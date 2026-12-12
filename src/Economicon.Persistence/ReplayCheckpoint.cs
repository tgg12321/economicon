// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Persistence;

/// <summary>
/// One tick of a run and the state hash the run was at after it: what a playback compares its own ticks
/// against to say where two runs first differ.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ReplayCheckpoint(long Tick, ulong Hash);
