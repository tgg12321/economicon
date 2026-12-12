// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// What one save cost the thread that wrote it (<see cref="SnapshotWriteThread.GetSave"/>): the compressing
/// and writing alone, in the units of the clock the thread was handed, the managed bytes it allocated for
/// them, and the uncompressed bytes of the snapshot it wrote, which is the writer's own count of that save
/// and not of the one after it. The wait for a save is in none of the three.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SaveCost(long Timestamps, long AllocatedBytes, long UncompressedBytes);
