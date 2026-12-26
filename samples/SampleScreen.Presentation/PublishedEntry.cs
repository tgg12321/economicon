// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace SampleScreen.Presentation;

/// <summary>
/// One row of the sample screen's table as a reader holds it: four fields, which are the four columns the
/// table shows. A row of a bound list is a plain struct whose fields are its columns, in column order, so the
/// row type is what decides how many columns the widgets bound to it show.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PublishedEntry
{
    /// <summary>The row's own number, which is its place in the simulation's set.</summary>
    public long Number;

    /// <summary>Which group the row is in: many rows share a value, so a sort by it is full of ties.</summary>
    public long Group;

    /// <summary>The row's reading, in the exact fixed point the simulation holds it in.</summary>
    public Fixed64 Reading;

    /// <summary>That reading as a share of the whole range, which is a ratio between zero and one.</summary>
    public Fixed64 Share;
}
