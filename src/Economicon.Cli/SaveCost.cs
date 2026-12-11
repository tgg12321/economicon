// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// What one save cost the thread that wrote it (<see cref="SnapshotWriteThread.GetSave"/>): the compressing
/// and writing alone, in the units of the clock the thread was handed, and the managed bytes it allocated for
/// them. The wait for a save is not in either number.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SaveCost(long Timestamps, long AllocatedBytes);
