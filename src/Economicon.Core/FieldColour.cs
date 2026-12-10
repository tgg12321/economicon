// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// One colour of a field image: eight bits a channel, no transparency, which is what the PNG encoder writes.
/// </summary>
/// <param name="Red">The red channel, 0 to 255.</param>
/// <param name="Green">The green channel, 0 to 255.</param>
/// <param name="Blue">The blue channel, 0 to 255.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FieldColour(byte Red, byte Green, byte Blue);
