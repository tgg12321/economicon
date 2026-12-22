// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace SampleBasePack;

/// <summary>
/// The payload of the scene's recolour command: how far along the pack's colours every figure moves. It is a
/// whole number of steps, never a measurement, so the command log reads the same on every machine.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct SceneRecolour(long Step)
{
    /// <summary>How many bytes one recolour takes in a command payload.</summary>
    public const int ByteCount = sizeof(long);
}
