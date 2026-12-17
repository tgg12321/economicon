// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>
/// A test component of three IEEE 754 binary32 fields, laid out in the order they are declared with no gap
/// between them: the vector a tier A world carries per entity, and what proves each decimal field is read at
/// its own offset and its own width (<c>ComponentLayout</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Velocity(float East, float North, float Up);
