// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// The parallel work one tick of a <see cref="BenchmarkScenario"/> hands a job scheduler, as its report says
/// it: the scheduler's thread count, which counts the calling thread, the chunk size the call was handed and
/// the chunks its elements were cut into.
/// </summary>
// Nothing reads its bytes, so the runtime may lay the fields out as it likes.
[StructLayout(LayoutKind.Auto)]
public readonly record struct ParallelWork(int ThreadCount, int ChunkSize, int ChunkCount);
