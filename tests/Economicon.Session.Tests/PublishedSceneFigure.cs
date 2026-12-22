// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Session.Tests;

/// <summary>
/// One figure of the sample scene as a reader holds it: the entity the row is of, where it stands in the
/// floating point a frame draws from, the figure's own number in the scene and the colour it is tinted.
/// The row type belongs to the reader's side, which is what keeps every float out of the sample's own
/// simulation assembly (work/m4-sample/progress.md, T1).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PublishedSceneFigure
{
    internal EntityId Entity;
    internal float East;
    internal float North;
    internal long Kind;
    internal long Tint;
}
