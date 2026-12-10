// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Testing;

/// <summary>
/// What a measured piece of code allocated: on the thread that ran it, and on the threads it handed work to
/// (<see cref="Allocation.MeasureEveryThread"/>). A tick allocates nothing on either, so a test that reads
/// bytes here is told which thread they were on.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AllocatedBytes(long OnTheCallingThread, long OnOtherThreads);
