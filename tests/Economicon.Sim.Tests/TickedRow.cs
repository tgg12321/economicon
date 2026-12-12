// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>
/// A published row that carries the tick it was copied on, so a reader can check every row of what it took
/// came from one publication and no half-written one ever reaches it. Sixteen bytes, the size of the two
/// <c>Fixed64</c> values <c>publish-load</c> publishes per entity.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct TickedRow(long Tick, long Value);
