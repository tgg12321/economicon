// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What the one command of the desync demo tells its action: which of the three differences to plant in the
/// world. Synthetic, with no game meaning: the demo exists so that two runs of one scenario can be made to
/// differ in exactly one field. Marked the way a module marks its own payloads, so the build writes its
/// writer and reader (<see cref="ByteFormatAttribute"/>).
/// </summary>
/// <param name="Plants">
/// <see cref="DesyncDemoModule.PlantsNothing"/>, <see cref="DesyncDemoModule.PlantsInTheLedger"/> or
/// <see cref="DesyncDemoModule.PlantsInAStock"/>; the action refuses any other.
/// </param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct DesyncPlant(int Plants)
{
    /// <summary>How many bytes one plant is as a command's payload.</summary>
    public const int ByteCount = sizeof(int);
}
