// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// When one frame started, when the CPU had handed its commands to the GPU, and when the GPU reported them
/// finished: three readings of <see cref="Stopwatch.GetTimestamp"/>, in that order.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FrameStamps(long Started, long Submitted, long Finished);
