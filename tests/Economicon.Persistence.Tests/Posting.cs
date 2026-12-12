// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The input of the test module's posting command: which row of the ledger to add to, and how much. Marked
/// the way a module marks its own payloads, so the build writes its writer and reader
/// (<see cref="ByteFormatAttribute"/>).
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal readonly partial record struct Posting(int Row, long Amount);
