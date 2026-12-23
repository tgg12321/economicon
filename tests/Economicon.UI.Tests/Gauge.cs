// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// A row laid out with a gap between its two columns, so a test can leave different bytes in the gap and
/// still hold the same values. Rows are copied as bytes, so the bytes of such a gap travel with the row.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct Gauge
{
    [FieldOffset(0)]
    public long Entity;

    [FieldOffset(16)]
    public Fixed64 Pressure;
}
