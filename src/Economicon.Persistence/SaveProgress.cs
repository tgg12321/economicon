// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Persistence;

/// <summary>
/// How far a save has got, in bytes and in chunks: what a host reads while <see cref="SnapshotWriter"/>
/// writes one or <see cref="SaveLoad"/> reads one (design section 4.2, background work reports progress).
/// </summary>
/// <param name="DoneBytes">
/// The bytes done so far. It rises to <paramref name="TotalBytes"/> and stays there until the next save or
/// load starts.
/// </param>
/// <param name="TotalBytes">
/// The bytes there are to do. A save counts the snapshot's uncompressed bytes, known before its first chunk
/// is written; the compressed bytes that reach the stream are fewer, and a host that showed a bar of them
/// would not know where it ends until the save was over. A load counts the save's own bytes, which it knows
/// from the file it is given.
/// </param>
/// <param name="DoneChunks">The chunks done so far, rising to <paramref name="TotalChunks"/>.</param>
/// <param name="TotalChunks">
/// The chunks there are to do. A save knows this from the bytes and its chunk size; a load learns it when it
/// has the save's bytes in hand, so it reports zero of zero until then.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SaveProgress(long DoneBytes, long TotalBytes, int DoneChunks, int TotalChunks);
