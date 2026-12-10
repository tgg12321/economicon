// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The 32-byte payload of a <see cref="SerializeLoadRecord"/> (work/m2-binary-format/goal.md,
/// <c>Performance</c>): an entity, a fixed-point number and three integers, the kinds an order to the
/// simulation is made of. A marked struct held inside another, written and read through its own pair.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct SerializeLoadPayload(
    EntityId Subject, Fixed64 Price, long Quantity, int Option, int Flags);
