// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// The input of the test module's stocking action: which row of the stock store to put a thing in, and which
/// thing. Marked the way a module marks its own payloads, so the build writes its writer and reader
/// (<see cref="ByteFormatAttribute"/>): the row (4) and the content reference (8). The row comes first, so
/// the reference sits at an offset of its own rather than at the start of the payload.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal readonly partial record struct Stocking(int Row, ContentRef Good)
{
    /// <summary>How many bytes one stocking is as a command's payload.</summary>
    internal const int ByteCount = sizeof(int) + sizeof(long);
}
