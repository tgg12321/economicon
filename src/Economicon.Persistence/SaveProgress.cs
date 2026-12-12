// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Persistence;

/// <summary>
/// How far a save has got, in the snapshot's own uncompressed bytes: what a host reads while
/// <see cref="SnapshotWriter"/> writes one (design section 4.2, background work reports progress).
/// </summary>
/// <param name="DoneBytes">
/// The bytes of the snapshot written so far, as compressed chunks. It rises to <paramref name="TotalBytes"/>
/// and stays there until the next save starts.
/// </param>
/// <param name="TotalBytes">
/// The snapshot's uncompressed byte count, known before its first chunk is written. The compressed bytes
/// that reach the stream are fewer, and are not what progress counts: a host that showed a bar of them
/// would not know where it ends until the save was over.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SaveProgress(long DoneBytes, long TotalBytes);
