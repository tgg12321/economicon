// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>The space a container keeps between its own edges and its children, in logical pixels.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Padding(int Left, int Top, int Right, int Bottom);
