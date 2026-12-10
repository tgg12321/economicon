// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core.Tests;

/// <summary>
/// A struct the build writes the byte format of (the engine's own generator), as a mod declares one: a
/// member of every kind with a fixed size, held as fields and as properties, and a marked struct inside it.
/// The order of the members here is the order of its bytes.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal partial record struct Order
{
    public byte Lane;
    public sbyte Shift;
    public short Floor;
    public ushort Bench;

    public int Batch { get; init; }

    public uint Serial { get; init; }

    public long Quantity { get; set; }

    public ulong Stamp { get; set; }

    public bool Rush;
    public Fixed64 Price;
    public EntityId Buyer;
    public Crate Crate;
}
