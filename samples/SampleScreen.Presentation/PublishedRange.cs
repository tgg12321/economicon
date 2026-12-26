// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace SampleScreen.Presentation;

/// <summary>
/// The one row of the sample's range publication as a reader holds it: the highest and the lowest reading the
/// lines held on that tick, which are the two values the screen's chart draws a series of each.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PublishedRange
{
    /// <summary>The highest reading any line held, in the exact fixed point the simulation holds it in.</summary>
    public Fixed64 Highest;

    /// <summary>The lowest.</summary>
    public Fixed64 Lowest;
}
