// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>
/// One published row as a reader holds it: two places and a count, all in the floating point a frame draws
/// from. The row type belongs to the reader's side, which is what keeps every float out of
/// <c>Economicon.Sim</c> (work/m4-publication/progress.md, T2).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PublishedPlace
{
    internal float East;
    internal float North;
    internal float People;
}
