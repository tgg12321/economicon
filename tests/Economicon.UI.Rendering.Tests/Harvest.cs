// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI.Rendering.Tests;

/// <summary>A row of the harvest list a bar chart is bound to: one field, because one column holds a bar.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Harvest
{
    public long Tonnes;
}
