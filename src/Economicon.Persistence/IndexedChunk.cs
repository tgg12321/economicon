// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Persistence;

/// <summary>
/// One chunk as a <see cref="SnapshotChunkIndex"/> found it: where its compressed bytes sit in the stream,
/// how many of them there are, how many bytes they give back, the hash those bytes must come to, and where
/// the first of them sits in the snapshot's uncompressed bytes.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct IndexedChunk(
    long At, int CompressedBytes, int UncompressedBytes, ulong Hash, long UncompressedAt);
