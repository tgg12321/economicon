// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// One heavy tick a benchmark fixture made long: the tick it fell on and how long that tick really took, as
/// the simulation thread observed it (<see cref="HeavyTicks"/>). A report lists these so a reader sees the
/// heavy ticks a measured window really held rather than the cadence they were asked for
/// (work/m4-frame-bench/goal.md, <c>Visibility</c>).
/// </summary>
/// <param name="Tick">The world's tick the fixture held open.</param>
/// <param name="Duration">How long that tick was held, measured around the hold itself.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct HeavyTick(long Tick, TimeSpan Duration);
