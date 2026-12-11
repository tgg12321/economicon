// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>
/// A test component of a field of every width a component may hold, signed and unsigned, laid out largest
/// first with no gap between them: what proves a field's value is widened to 64 bits the way its own type
/// says. <see cref="Filler"/> is there because the fields would otherwise take 22 of the 24 bytes the struct
/// is aligned to, and a component's fields must fill its bytes (<c>ComponentLayout</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Widths(
    long Whole,
    uint Unsigned,
    int Signed,
    ushort SmallUnsigned,
    short Small,
    byte TinyUnsigned,
    sbyte Tiny,
    short Filler);
