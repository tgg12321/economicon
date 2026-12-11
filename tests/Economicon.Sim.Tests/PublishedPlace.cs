// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// One published row as a reader holds it: the entity the row is of, two places and a count, the numbers
/// all in the floating point a frame draws from. The row type belongs to the reader's side, which is what
/// keeps every float out of <c>Economicon.Sim</c> (work/m4-publication/progress.md, T2). A publication of
/// table store columns leaves the entity unset: its rows are the store's own and are of no entity.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PublishedPlace
{
    internal EntityId Entity;
    internal float East;
    internal float North;
    internal float People;
}
