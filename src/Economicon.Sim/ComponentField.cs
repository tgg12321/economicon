// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// Where one field of a component's values is and what it holds, worked out once when the component is
/// registered: a field is read from an entity's bytes with no reflection and nothing allocated
/// (<c>ComponentLayout</c>).
/// </summary>
/// <param name="Type">The type the field holds, which is what a caller picks its reading by.</param>
/// <param name="Offset">How many bytes into a value the field's own bytes start.</param>
/// <param name="Bytes">How many bytes the field takes.</param>
/// <param name="Signed">Whether the field's number carries a sign, and so widens by its sign and not by zero.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct ComponentField(Type Type, int Offset, int Bytes, bool Signed);
