// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI.Tests;

/// <summary>
/// A row of the station list a screen shows as a list: one field, because a list shows one column.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Station
{
    public long Entity;
}
