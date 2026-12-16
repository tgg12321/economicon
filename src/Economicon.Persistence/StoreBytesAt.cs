// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Persistence;

/// <summary>
/// One entry of a snapshot's store directory: where that store's byte form starts in the snapshot's
/// uncompressed bytes, and how many bytes it is.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct StoreBytesAt(long At, int Length);
