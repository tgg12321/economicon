// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace SampleScreen.Presentation;

/// <summary>
/// One line of the sample screen's data as a reader holds it: one field, which is the one column a list on
/// the screen shows. A row of a bound list is a plain struct whose fields are its columns, in column order,
/// so the row type is what decides how many columns the widgets bound to it show.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PublishedLine
{
    /// <summary>The line's reading, in the exact fixed point the simulation holds it in.</summary>
    public Fixed64 Reading;
}
