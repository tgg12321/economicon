// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace SampleScene.Presentation;

/// <summary>
/// One figure of the sample scene as a reader holds it: the entity the row is of, where it stands in the
/// floating point a frame draws from, the figure's own number in the scene and the colour it is tinted.
/// The row type belongs to the reader's side, which is what keeps every float out of the sample's own
/// simulation assembly (work/m4-sample/progress.md, T1).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PublishedSceneFigure
{
    /// <summary>The entity this row is of.</summary>
    public EntityId Entity;

    /// <summary>How far east the figure stands, in whole units.</summary>
    public float East;

    /// <summary>How far north the figure stands, in whole units.</summary>
    public float North;

    /// <summary>The figure's own number in the scene.</summary>
    public long Kind;

    /// <summary>Which of the scene's colours the figure is tinted.</summary>
    public long Tint;
}
