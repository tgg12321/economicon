// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// A row of the reading list a screen shows as a table: one field a column, in column order.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Reading
{
    public long Entity;

    public Fixed64 Degrees;
}
